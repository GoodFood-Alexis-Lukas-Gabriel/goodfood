using System.Text.Json;
using SagaOrchestrator.Domain;

namespace SagaOrchestrator.Messaging;

/// <summary>
/// Commande à envoyer, enregistrée dans la même transaction que l'état de la Saga (outbox) :
/// si la Saga a changé d'état, sa commande finira par partir, même si RabbitMQ ou le pod tombe
/// entre-temps.
/// </summary>
public class OutboxMessage
{
    private OutboxMessage()
    {
    }

    /// <summary>
    /// Identifiant de la ligne. Ce n'est pas l'eventId : un nouvel essai renvoie la même
    /// commande, avec le même eventId, dans une nouvelle ligne.
    /// </summary>
    public Guid Id { get; private set; }

    public Guid EventId { get; private set; }

    public string Exchange { get; private set; } = "";

    public string RoutingKey { get; private set; } = "";

    public string EventType { get; private set; } = "";

    public Guid OrderId { get; private set; }

    /// <summary>Enveloppe complète, en JSON, telle qu'elle sera publiée.</summary>
    public string Body { get; private set; } = "";

    public DateTimeOffset OccurredAt { get; private set; }

    /// <summary>Null tant que le broker n'a pas confirmé la publication.</summary>
    public DateTimeOffset? PublishedAt { get; private set; }

    public void MarkPublished(DateTimeOffset now) => PublishedAt = now;

    public MessageEnvelope Envelope() =>
        JsonSerializer.Deserialize<MessageEnvelope>(Body, MessageEnvelope.Json)
        ?? throw new InvalidOperationException($"Message {Id} illisible dans l'outbox.");

    /// <summary>La commande de la Saga, dans son enveloppe : correlationId et orderId repris de la Saga.</summary>
    public static OutboxMessage For(OrderSaga saga, SagaCommand command, DateTimeOffset now)
    {
        var (routingKey, eventType) = RabbitMqTopology.Route(command);
        var envelope = new MessageEnvelope(
            command.CommandId,
            eventType,
            SagaMessages.Version,
            saga.CorrelationId,
            saga.OrderId,
            now,
            JsonSerializer.SerializeToElement(Payload(command), MessageEnvelope.Json));

        return new OutboxMessage
        {
            Id = Guid.CreateVersion7(now),
            EventId = envelope.EventId,
            Exchange = RabbitMqTopology.CommandsExchange,
            RoutingKey = routingKey,
            EventType = eventType,
            OrderId = saga.OrderId,
            Body = JsonSerializer.Serialize(envelope, MessageEnvelope.Json),
            OccurredAt = now,
        };
    }

    private static object Payload(SagaCommand command) => command switch
    {
        InitiatePayment payment => new InitiatePaymentPayload(payment.Amount, payment.Currency),
        CreateDelivery delivery => new CreateDeliveryPayload(
            delivery.CustomerId,
            delivery.RestaurantId,
            delivery.Delivery.RestaurantName,
            delivery.Delivery.PickupAddress,
            delivery.Delivery.DeliveryAddress),
        CancelOrder cancel => new CancelOrderPayload(cancel.Reason),
        CompleteOrder => new CompleteOrderPayload(),
        _ => throw new ArgumentOutOfRangeException(nameof(command), command.GetType().Name, "Commande sans contenu connu."),
    };
}
