using System.Text.Json;
using OrderService.Domain;

namespace OrderService.Messaging;

/// <summary>
/// Message à publier, enregistré dans la même transaction que la commande (outbox) : si la
/// commande existe, son message finira par partir, même si RabbitMQ ou le pod tombe entre-temps.
/// </summary>
public class OutboxMessage
{
    private OutboxMessage()
    {
    }

    /// <summary>L'eventId du message.</summary>
    public Guid Id { get; private set; }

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

    /// <summary>OrderPlaced d'une commande qui vient d'être créée.</summary>
    public static OutboxMessage OrderPlaced(Order order, string correlationId)
    {
        var payload = new OrderPlacedPayload(
            order.CustomerId,
            order.RestaurantId,
            order.RestaurantName,
            order.PickupAddress,
            order.DeliveryAddress,
            order.TotalAmount,
            OrderMessages.Currency,
            order.Items.Select(i => new OrderPlacedItem(i.MenuItemId, i.ProductName, i.UnitPrice, i.Quantity)).ToList());

        var envelope = new MessageEnvelope(
            Guid.CreateVersion7(order.CreatedAt),
            OrderMessages.OrderPlaced,
            OrderMessages.Version,
            correlationId,
            order.Id,
            order.CreatedAt,
            JsonSerializer.SerializeToElement(payload, MessageEnvelope.Json));

        return new OutboxMessage
        {
            Id = envelope.EventId,
            Exchange = RabbitMqTopology.EventsExchange,
            RoutingKey = RabbitMqTopology.OrderPlacedRoutingKey,
            EventType = envelope.EventType,
            OrderId = order.Id,
            Body = JsonSerializer.Serialize(envelope, MessageEnvelope.Json),
            OccurredAt = order.CreatedAt,
        };
    }
}

/// <summary>Message reçu et déjà traité (inbox) : un message revu avec le même eventId est ignoré.</summary>
public class ProcessedMessage
{
    private ProcessedMessage()
    {
    }

    public ProcessedMessage(MessageEnvelope envelope, DateTimeOffset now)
    {
        EventId = envelope.EventId;
        EventType = envelope.EventType;
        OrderId = envelope.OrderId;
        ProcessedAt = now;
    }

    public Guid EventId { get; private set; }

    public string EventType { get; private set; } = "";

    public Guid OrderId { get; private set; }

    public DateTimeOffset ProcessedAt { get; private set; }
}
