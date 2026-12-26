namespace SagaOrchestrator.Messaging;

/// <summary>
/// Événement reçu et déjà traité (inbox), enregistré dans la même transaction que l'état de la
/// Saga : un message revu avec le même eventId (redelivery de RabbitMQ, nouvel essai après un
/// échec passager) est ignoré, même si la Saga n'aurait pas reconnu le doublon d'elle-même.
/// </summary>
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
