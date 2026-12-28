using System.Text.Json;
using System.Text.Json.Serialization;

namespace SagaOrchestrator.Messaging;

/// <summary>
/// Enveloppe commune des messages RabbitMQ (contrat : apis/events/envelope.v1.schema.json).
/// Le contenu propre au message est dans <see cref="Payload"/>. Même forme qu'Order Service.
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

    /// <summary>Le contenu du message, lu dans le type attendu.</summary>
    /// <exception cref="MessageRejectedException">Contenu illisible.</exception>
    public T ReadPayload<T>()
    {
        try
        {
            return Payload.Deserialize<T>(Json) ?? throw new MessageRejectedException($"{EventType} sans contenu.");
        }
        catch (JsonException error)
        {
            throw new MessageRejectedException($"Contenu de {EventType} illisible : {error.Message}");
        }
    }
}

/// <summary>Message qu'aucun nouvel essai ne rendra traitable : il part en DLQ.</summary>
public class MessageRejectedException(string reason) : Exception(reason);

/// <summary>Noms et version des messages de la Saga (apis/asyncapi/saga-orchestrator.v1.yaml).</summary>
public static class SagaMessages
{
    public const int Version = 1;

    // Reçus, sur saga-orchestrator.events.
    public const string OrderPlaced = "OrderPlaced";
    public const string PaymentAuthorized = "PaymentAuthorized";
    public const string PaymentFailed = "PaymentFailed";
    public const string DeliveryCreated = "DeliveryCreated";
    public const string DeliveryFailed = "DeliveryFailed";
    public const string DeliveryCompleted = "DeliveryCompleted";

    // Envoyés, sur goodfood.commands.
    public const string InitiatePayment = "InitiatePayment";
    public const string CreateDelivery = "CreateDelivery";
    public const string CancelOrder = "CancelOrder";
    public const string CompleteOrder = "CompleteOrder";
}
