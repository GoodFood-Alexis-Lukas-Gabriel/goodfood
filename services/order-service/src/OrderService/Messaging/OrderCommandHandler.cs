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
}

public interface IOrderCommandHandler
{
    /// <exception cref="MessageRejectedException">Message non traitable.</exception>
    Task<HandlingOutcome> HandleAsync(MessageEnvelope envelope, CancellationToken cancellationToken);
}

/// <summary>
/// Applique CancelOrder et CompleteOrder. Le changement de statut et l'eventId (inbox) sont
/// enregistrés dans la même transaction : un message revu après un crash ou une redelivery
/// est reconnu et ignoré.
/// </summary>
public class OrderCommandHandler(OrderDbContext db, TimeProvider clock, ILogger<OrderCommandHandler> logger) : IOrderCommandHandler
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

        bool changed;
        try
        {
            changed = envelope.EventType switch
            {
                OrderMessages.CancelOrder => Cancel(order, envelope),
                OrderMessages.CompleteOrder => order.Complete(),
                _ => throw new MessageRejectedException($"Type de message inconnu : {envelope.EventType}."),
            };
        }
        catch (OrderTransitionException error)
        {
            throw new MessageRejectedException(error.Message);
        }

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

        logger.LogInformation(
            "{EventType} appliqué : commande {OrderId} en {Status}",
            envelope.EventType, order.Id, OrderStatusCodes.ToCode(order.Status));
        return changed ? HandlingOutcome.Applied : HandlingOutcome.AlreadyDone;
    }

    private static bool Cancel(Order order, MessageEnvelope envelope)
    {
        try
        {
            var payload = envelope.Payload.Deserialize<CancelOrderPayload>(MessageEnvelope.Json);
            if (string.IsNullOrWhiteSpace(payload?.Reason))
            {
                throw new MessageRejectedException("CancelOrder sans raison.");
            }
        }
        catch (JsonException)
        {
            throw new MessageRejectedException("Contenu de CancelOrder illisible.");
        }

        return order.Cancel();
    }
}
