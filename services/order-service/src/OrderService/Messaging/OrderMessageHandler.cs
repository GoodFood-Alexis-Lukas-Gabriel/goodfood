using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using OrderService.Data;
using OrderService.Domain;

namespace OrderService.Messaging;

/// <summary>Message qu'aucun nouvel essai ne rendra traitable : il part en DLQ.</summary>
public class MessageRejectedException(string reason) : Exception(reason);

public enum HandlingOutcome
{
    /// <summary>Appliqué à la commande.</summary>
    Applied,

    /// <summary>Déjà traité (même eventId) ou sans effet (commande déjà dans ce statut) : rien à faire.</summary>
    AlreadyDone,

    /// <summary>Événement en retard : il ferait reculer la commande, ou elle est annulée ou livrée. Ignoré et tracé (D-25).</summary>
    Ignored,
}

public interface IOrderMessageHandler
{
    /// <exception cref="MessageRejectedException">Message non traitable.</exception>
    Task<HandlingOutcome> HandleAsync(MessageEnvelope envelope, CancellationToken cancellationToken);
}

/// <summary>
/// Applique les commandes de la Saga (CancelOrder, CompleteOrder) et suit les événements de
/// Payment et de Delivery (PaymentAuthorized, DeliveryCreated, DeliveryPickedUp, D-25). Le
/// changement de statut et l'eventId (inbox) sont enregistrés dans la même transaction : un
/// message revu après un crash ou une redelivery est reconnu et ignoré.
/// </summary>
public class OrderMessageHandler(OrderDbContext db, TimeProvider clock, ILogger<OrderMessageHandler> logger) : IOrderMessageHandler
{
    public async Task<HandlingOutcome> HandleAsync(MessageEnvelope envelope, CancellationToken cancellationToken)
    {
        if (envelope.EventVersion != OrderMessages.Version)
        {
            throw new MessageRejectedException($"Version {envelope.EventVersion} de {envelope.EventType} inconnue.");
        }

        if (await db.ProcessedMessages.AnyAsync(m => m.EventId == envelope.EventId, cancellationToken))
        {
            logger.LogInformation("Message {EventId} déjà traité : ignoré", envelope.EventId);
            return HandlingOutcome.AlreadyDone;
        }

        var order = await db.Orders.FirstOrDefaultAsync(o => o.Id == envelope.OrderId, cancellationToken)
            ?? throw new MessageRejectedException($"Commande {envelope.OrderId} inconnue.");

        var statusBefore = order.Status;
        var outcome = Apply(order, envelope);

        db.ProcessedMessages.Add(new ProcessedMessage(envelope, clock.GetUtcNow()));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Le même message, traité en même temps par un autre consommateur, a été enregistré le premier.
            return HandlingOutcome.AlreadyDone;
        }

        if (outcome == HandlingOutcome.Ignored)
        {
            logger.LogWarning(
                "{EventType} en retard ignoré : la commande {OrderId} est déjà {Status}",
                envelope.EventType, order.Id, OrderStatusCodes.ToCode(statusBefore));
        }
        else
        {
            logger.LogInformation(
                "{EventType} appliqué : commande {OrderId} en {Status}",
                envelope.EventType, order.Id, OrderStatusCodes.ToCode(order.Status));
        }

        return outcome;
    }

    private static HandlingOutcome Apply(Order order, MessageEnvelope envelope)
    {
        try
        {
            return envelope.EventType switch
            {
                OrderMessages.CancelOrder => CommandOutcome(Cancel(order, envelope)),
                OrderMessages.CompleteOrder => CommandOutcome(order.Complete()),
                OrderMessages.PaymentAuthorized => Follow(order, envelope, OrderStatus.Paid,
                    (PaymentAuthorizedPayload p) => p.PaymentId != Guid.Empty),
                OrderMessages.DeliveryCreated => Follow(order, envelope, OrderStatus.DeliveryPending,
                    (DeliveryCreatedPayload p) => p.DeliveryId != Guid.Empty),
                OrderMessages.DeliveryPickedUp => Follow(order, envelope, OrderStatus.InDelivery,
                    (DeliveryPickedUpPayload p) => p.DeliveryId != Guid.Empty && !string.IsNullOrWhiteSpace(p.CourierId)),
                _ => throw new MessageRejectedException($"Type de message inconnu : {envelope.EventType}."),
            };
        }
        catch (OrderTransitionException error)
        {
            throw new MessageRejectedException(error.Message);
        }
    }

    /// <summary>Une commande de la Saga déjà appliquée est sans effet (D-21).</summary>
    private static HandlingOutcome CommandOutcome(bool changed) => changed ? HandlingOutcome.Applied : HandlingOutcome.AlreadyDone;

    private static bool Cancel(Order order, MessageEnvelope envelope)
    {
        var payload = ReadPayload<CancelOrderPayload>(envelope);
        if (string.IsNullOrWhiteSpace(payload?.Reason))
        {
            throw new MessageRejectedException("CancelOrder sans raison.");
        }

        return order.Cancel();
    }

    /// <summary>
    /// Un événement de Payment ou de Delivery fait avancer la commande ; s'il arrive en retard,
    /// il est ignoré. Order ne garde rien de son contenu, mais un contenu sans ses champs
    /// obligatoires part en DLQ : c'est le signe d'un publieur qui ne suit plus le contrat.
    /// </summary>
    private static HandlingOutcome Follow<TPayload>(Order order, MessageEnvelope envelope, OrderStatus reached, Func<TPayload, bool> isComplete)
    {
        var payload = ReadPayload<TPayload>(envelope);
        if (payload is null || !isComplete(payload))
        {
            throw new MessageRejectedException($"{envelope.EventType} sans ses champs obligatoires.");
        }

        return order.AdvanceTo(reached) ? HandlingOutcome.Applied : HandlingOutcome.Ignored;
    }

    private static TPayload? ReadPayload<TPayload>(MessageEnvelope envelope)
    {
        try
        {
            return envelope.Payload.Deserialize<TPayload>(MessageEnvelope.Json);
        }
        catch (JsonException)
        {
            throw new MessageRejectedException($"Contenu de {envelope.EventType} illisible.");
        }
    }
}
