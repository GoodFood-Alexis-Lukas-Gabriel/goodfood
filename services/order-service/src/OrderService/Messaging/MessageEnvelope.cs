using System.Text.Json;
using System.Text.Json.Serialization;
using OrderService.Domain;

namespace OrderService.Messaging;

/// <summary>
/// Enveloppe commune des messages RabbitMQ (contrat : apis/events/envelope.v1.schema.json).
/// Le contenu propre au message est dans <see cref="Payload"/>.
/// </summary>
public record MessageEnvelope(
    Guid EventId,
    string EventType,
    int EventVersion,
    string CorrelationId,
    Guid OrderId,
    DateTimeOffset OccurredAt,
    JsonElement Payload)
{
    /// <summary>
    /// JSON camelCase, nombres en nombres : le format lu par Django et Spring. Un champ
    /// facultatif absent n'est pas écrit : les contrats n'acceptent pas null à sa place.
    /// </summary>
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = JsonNumberHandling.Strict,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public byte[] ToUtf8Bytes() => JsonSerializer.SerializeToUtf8Bytes(this, Json);

    /// <summary>Lit une enveloppe ; null si le corps n'est pas une enveloppe complète.</summary>
    public static MessageEnvelope? TryParse(ReadOnlySpan<byte> body)
    {
        try
        {
            var envelope = JsonSerializer.Deserialize<MessageEnvelope>(body, Json);
            return envelope is { EventId: var id, OrderId: var orderId, EventType: { Length: > 0 }, CorrelationId: { Length: > 0 } }
                   && id != Guid.Empty && orderId != Guid.Empty && envelope.EventVersion > 0
                   && envelope.Payload.ValueKind == JsonValueKind.Object
                ? envelope
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

/// <summary>Noms et versions des messages d'Order Service (apis/asyncapi/order-service.v1.yaml).</summary>
public static class OrderMessages
{
    public const string OrderPlaced = "OrderPlaced";
    public const string CancelOrder = "CancelOrder";
    public const string CompleteOrder = "CompleteOrder";

    // Événements de Payment et de Delivery, suivis par Order (D-25).
    public const string PaymentAuthorized = "PaymentAuthorized";
    public const string DeliveryCreated = "DeliveryCreated";
    public const string DeliveryPickedUp = "DeliveryPickedUp";

    public const int Version = 1;

    /// <summary>Devise de tous les montants : France, Belgique et Luxembourg utilisent l'euro.</summary>
    public const string Currency = "EUR";
}

public record OrderPlacedPayload(
    string CustomerId,
    Guid RestaurantId,
    string RestaurantName,
    PostalAddress PickupAddress,
    PostalAddress DeliveryAddress,
    decimal TotalAmount,
    string Currency,
    IReadOnlyList<OrderPlacedItem> Items);

public record OrderPlacedItem(Guid MenuItemId, string ProductName, decimal UnitPrice, int Quantity);

public record CancelOrderPayload(string Reason);

public record PaymentAuthorizedPayload(Guid PaymentId);

public record DeliveryCreatedPayload(Guid DeliveryId);

public record DeliveryPickedUpPayload(Guid DeliveryId, string CourierId);
