using RabbitMQ.Client;
using SagaOrchestrator.Domain;

namespace SagaOrchestrator.Messaging;

/// <summary>
/// Exchanges, files et routing keys de la Saga (apis/asyncapi/README.md et
/// saga-orchestrator.v1.yaml : le code les reprend, voir la dette DL-14). Les déclarations sont
/// idempotentes : chaque démarrage les rejoue sans rien changer.
/// </summary>
public static class RabbitMqTopology
{
    public const string EventsExchange = "goodfood.events";
    public const string CommandsExchange = "goodfood.commands";
    public const string DeadLetterExchange = "goodfood.dlx";

    public const string EventsQueue = "saga-orchestrator.events";
    public const string RetryQueue = EventsQueue + ".retry";
    public const string DeadLetterQueue = EventsQueue + ".dlq";

    /// <summary>Événements que la Saga écoute, par routing key.</summary>
    public static readonly IReadOnlyList<string> ListenedRoutingKeys =
    [
        "order.placed",
        "payment.authorized",
        "payment.failed",
        "delivery.created",
        "delivery.failed",
        "delivery.completed",
    ];

    /// <summary>En-tête qui compte les nouveaux essais d'un message.</summary>
    public const string RetryCountHeader = "x-retry-count";

    /// <summary>En-tête qui dit pourquoi un message est parti en DLQ.</summary>
    public const string ErrorHeader = "x-error";

    /// <summary>Routing key et nom de chaque commande envoyée, sur l'exchange des commandes.</summary>
    public static (string RoutingKey, string EventType) Route(SagaCommand command) => command switch
    {
        InitiatePayment => ("payment.initiate", SagaMessages.InitiatePayment),
        CreateDelivery => ("delivery.create", SagaMessages.CreateDelivery),
        CancelOrder => ("order.cancel", SagaMessages.CancelOrder),
        CompleteOrder => ("order.complete", SagaMessages.CompleteOrder),
        _ => throw new ArgumentOutOfRangeException(nameof(command), command.GetType().Name, "Commande sans route."),
    };

    public static async Task DeclareAsync(IChannel channel, TimeSpan retryDelay, CancellationToken cancellationToken)
    {
        await channel.ExchangeDeclareAsync(EventsExchange, ExchangeType.Topic, durable: true, autoDelete: false, cancellationToken: cancellationToken);
        await channel.ExchangeDeclareAsync(CommandsExchange, ExchangeType.Direct, durable: true, autoDelete: false, cancellationToken: cancellationToken);
        await channel.ExchangeDeclareAsync(DeadLetterExchange, ExchangeType.Direct, durable: true, autoDelete: false, cancellationToken: cancellationToken);

        // Un message rejeté par la file principale part en DLQ, même sans passer par le code.
        await channel.QueueDeclareAsync(EventsQueue, durable: true, exclusive: false, autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-dead-letter-exchange"] = DeadLetterExchange,
                ["x-dead-letter-routing-key"] = DeadLetterQueue,
            },
            cancellationToken: cancellationToken);
        foreach (var routingKey in ListenedRoutingKeys)
        {
            await channel.QueueBindAsync(EventsQueue, EventsExchange, routingKey, cancellationToken: cancellationToken);
        }

        // Attente avant un nouvel essai : le message expire dans .retry et revient dans la file principale.
        await channel.QueueDeclareAsync(RetryQueue, durable: true, exclusive: false, autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-message-ttl"] = (int)retryDelay.TotalMilliseconds,
                ["x-dead-letter-exchange"] = "",
                ["x-dead-letter-routing-key"] = EventsQueue,
            },
            cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(DeadLetterQueue, durable: true, exclusive: false, autoDelete: false, cancellationToken: cancellationToken);
        await channel.QueueBindAsync(DeadLetterQueue, DeadLetterExchange, DeadLetterQueue, cancellationToken: cancellationToken);
    }

    /// <summary>Propriétés AMQP d'un message : elles reprennent l'enveloppe.</summary>
    public static BasicProperties Properties(MessageEnvelope envelope, IDictionary<string, object?>? headers = null) => new()
    {
        MessageId = envelope.EventId.ToString(),
        Type = envelope.EventType,
        CorrelationId = envelope.CorrelationId,
        ContentType = "application/json",
        ContentEncoding = "utf-8",
        DeliveryMode = DeliveryModes.Persistent,
        Timestamp = new AmqpTimestamp(envelope.OccurredAt.ToUnixTimeSeconds()),
        Headers = headers,
    };
}
