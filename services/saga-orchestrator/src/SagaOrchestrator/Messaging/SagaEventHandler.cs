using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using SagaOrchestrator.Data;
using SagaOrchestrator.Domain;

namespace SagaOrchestrator.Messaging;

public interface ISagaEventHandler
{
    /// <exception cref="MessageRejectedException">Message non traitable.</exception>
    Task<SagaStep> HandleAsync(MessageEnvelope envelope, CancellationToken cancellationToken);
}

/// <summary>
/// Applique un événement reçu à la Saga de sa commande. Le nouvel état, les commandes à envoyer
/// (outbox) et l'eventId reçu (inbox) sont enregistrés dans la même transaction. La ligne de la
/// Saga est verrouillée (FOR UPDATE) le temps du traitement : deux événements, ou un événement
/// et un délai dépassé, traités en même temps par deux pods, passent l'un après l'autre.
/// </summary>
public class SagaEventHandler(
    SagaDbContext db,
    TimeProvider clock,
    IOptions<SagaTimeouts> timeouts,
    ILogger<SagaEventHandler> logger) : ISagaEventHandler
{
    public async Task<SagaStep> HandleAsync(MessageEnvelope envelope, CancellationToken cancellationToken)
    {
        if (envelope.EventVersion != SagaMessages.Version)
        {
            throw new MessageRejectedException($"Version {envelope.EventVersion} de {envelope.EventType} inconnue.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var saga = await db.Sagas
            .FromSql($"SELECT * FROM order_sagas WHERE order_id = {envelope.OrderId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);
        var now = clock.GetUtcNow();

        SagaStep step;
        // Lu après le verrou : un pod qui traitait le même message en même temps a fini, et son
        // eventId est visible. Un message déjà traité a sa Saga, car un message refusé n'est pas gardé.
        if (saga is not null && await db.ProcessedMessages.AnyAsync(m => m.EventId == envelope.EventId, cancellationToken))
        {
            step = SagaStep.Ignored(saga.State, "message déjà traité (même eventId)");
            SagaStepLog.Write(logger, saga, step);
            return step;
        }

        if (envelope.EventType == SagaMessages.OrderPlaced)
        {
            if (saga is not null)
            {
                step = SagaStep.Ignored(saga.State, "OrderPlaced déjà reçu");
                SagaStepLog.Write(logger, saga, step);
                return step;
            }

            (saga, step) = OrderSaga.Start(PlacedOrder(envelope), now, timeouts.Value);
            db.Sagas.Add(saga);
        }
        else
        {
            if (saga is null)
            {
                throw new MessageRejectedException($"{envelope.EventType} pour la commande {envelope.OrderId}, qui n'a pas de Saga.");
            }

            step = Apply(saga, envelope, now);
        }

        db.OutboxMessages.AddRange(step.Commands.Select(command => OutboxMessage.For(saga, command, now)));
        db.ProcessedMessages.Add(new ProcessedMessage(envelope, now));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Le même OrderPlaced, traité en même temps par un autre consommateur, a créé la Saga le premier.
            step = SagaStep.Ignored(SagaState.PaymentPending, "OrderPlaced déjà reçu");
            logger.LogInformation("Saga {OrderId} : OrderPlaced reçu deux fois en même temps, un seul traité", envelope.OrderId);
            return step;
        }

        SagaStepLog.Write(logger, saga, step);
        return step;
    }

    private SagaStep Apply(OrderSaga saga, MessageEnvelope envelope, DateTimeOffset now)
    {
        switch (envelope.EventType)
        {
            case SagaMessages.PaymentAuthorized:
                var authorized = envelope.ReadPayload<PaymentAuthorizedPayload>();
                return saga.OnPaymentAuthorized(Required(authorized.PaymentId, "paymentId"), now, timeouts.Value);

            case SagaMessages.PaymentFailed:
                var failed = envelope.ReadPayload<PaymentFailedPayload>();
                return saga.OnPaymentFailed(Required(failed.PaymentId, "paymentId"), Required(failed.Failure, "failure"), Required(failed.Reason, "reason"), now);

            case SagaMessages.DeliveryCreated:
                var created = envelope.ReadPayload<DeliveryCreatedPayload>();
                return saga.OnDeliveryCreated(Required(created.DeliveryId, "deliveryId"), now, timeouts.Value);

            case SagaMessages.DeliveryFailed:
                var deliveryFailed = envelope.ReadPayload<DeliveryFailedPayload>();
                return saga.OnDeliveryFailed(Required(deliveryFailed.Reason, "reason"), now);

            case SagaMessages.DeliveryCompleted:
                var completed = envelope.ReadPayload<DeliveryCompletedPayload>();
                return saga.OnDeliveryCompleted(Required(completed.DeliveryId, "deliveryId"), now);

            default:
                throw new MessageRejectedException($"Type de message inconnu : {envelope.EventType}.");
        }
    }

    private static PlacedOrder PlacedOrder(MessageEnvelope envelope)
    {
        var placed = envelope.ReadPayload<OrderPlacedPayload>();
        if (placed.TotalAmount <= 0)
        {
            throw new MessageRejectedException("OrderPlaced sans montant positif.");
        }

        return new PlacedOrder(
            envelope.OrderId,
            envelope.CorrelationId,
            Required(placed.CustomerId, "customerId"),
            Required(placed.RestaurantId, "restaurantId"),
            placed.TotalAmount,
            Required(placed.Currency, "currency"),
            new DeliveryRequest
            {
                RestaurantName = Required(placed.RestaurantName, "restaurantName"),
                PickupAddress = placed.PickupAddress ?? throw Missing("pickupAddress"),
                DeliveryAddress = placed.DeliveryAddress ?? throw Missing("deliveryAddress"),
            });
    }

    private static string Required(string? value, string field) =>
        string.IsNullOrWhiteSpace(value) ? throw Missing(field) : value;

    private static Guid Required(Guid value, string field) =>
        value == Guid.Empty ? throw Missing(field) : value;

    private static MessageRejectedException Missing(string field) => new($"Champ {field} absent ou vide.");
}
