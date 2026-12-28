using RabbitMQ.Client;

namespace OrderService.Messaging;

/// <summary>
/// Exchanges, files et routing keys d'Order Service (apis/asyncapi/README.md et
/// order-service.v1.yaml : le code les reprend, voir la dette DL-14). Les déclarations sont
/// idempotentes : chaque démarrage les rejoue sans rien changer.
/// </summary>
public static class RabbitMqTopology
{
    public const string EventsExchange = "goodfood.events";
    public const string CommandsExchange = "goodfood.commands";
    public const string DeadLetterExchange = "goodfood.dlx";

    public const string OrderPlacedRoutingKey = "order.placed";
    public const string CancelOrderRoutingKey = "order.cancel";
    public const string CompleteOrderRoutingKey = "order.complete";

    // Événements de Payment et de Delivery que suit la commande (D-25).
    public const string PaymentAuthorizedRoutingKey = "payment.authorized";
    public const string DeliveryCreatedRoutingKey = "delivery.created";
    public const string DeliveryPickedUpRoutingKey = "delivery.picked-up";

    /// <summary>Commandes de la Saga : CancelOrder, CompleteOrder.</summary>
    public static readonly QueueRoute Commands = new(
        "order-service.commands", CommandsExchange, [CancelOrderRoutingKey, CompleteOrderRoutingKey]);

    /// <summary>Événements de Payment et de Delivery (D-25).</summary>
    public static readonly QueueRoute Events = new(
        "order-service.events", EventsExchange, [PaymentAuthorizedRoutingKey, DeliveryCreatedRoutingKey, DeliveryPickedUpRoutingKey]);

    /// <summary>Les files qu'Order consomme.</summary>
    public static readonly IReadOnlyList<QueueRoute> ConsumedQueues = [Commands, Events];

    /// <summary>En-tête qui compte les nouveaux essais d'un message.</summary>
    public const string RetryCountHeader = "x-retry-count";

    /// <summary>En-tête qui dit pourquoi un message est parti en DLQ.</summary>
    public const string ErrorHeader = "x-error";

    public static async Task DeclareAsync(IChannel channel, TimeSpan retryDelay, CancellationToken cancellationToken)
    {
        await channel.ExchangeDeclareAsync(EventsExchange, ExchangeType.Topic, durable: true, autoDelete: false, cancellationToken: cancellationToken);
        await channel.ExchangeDeclareAsync(CommandsExchange, ExchangeType.Direct, durable: true, autoDelete: false, cancellationToken: cancellationToken);
        await channel.ExchangeDeclareAsync(DeadLetterExchange, ExchangeType.Direct, durable: true, autoDelete: false, cancellationToken: cancellationToken);

        foreach (var queue in ConsumedQueues)
        {
            await DeclareQueueAsync(channel, queue, retryDelay, cancellationToken);
        }
    }

    /// <summary>Une file, sa file d'attente avant un nouvel essai (.retry) et sa DLQ.</summary>
    private static async Task DeclareQueueAsync(IChannel channel, QueueRoute queue, TimeSpan retryDelay, CancellationToken cancellationToken)
    {
        // Un message rejeté par la file principale part en DLQ, même sans passer par le code.
        await channel.QueueDeclareAsync(queue.Name, durable: true, exclusive: false, autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-dead-letter-exchange"] = DeadLetterExchange,
                ["x-dead-letter-routing-key"] = queue.DeadLetterQueue,
            },
            cancellationToken: cancellationToken);
        foreach (var routingKey in queue.RoutingKeys)
        {
            await channel.QueueBindAsync(queue.Name, queue.Exchange, routingKey, cancellationToken: cancellationToken);
        }

        // Attente avant un nouvel essai : le message expire dans .retry et revient dans la file principale.
        await channel.QueueDeclareAsync(queue.RetryQueue, durable: true, exclusive: false, autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-message-ttl"] = (int)retryDelay.TotalMilliseconds,
                ["x-dead-letter-exchange"] = "",
                ["x-dead-letter-routing-key"] = queue.Name,
            },
            cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(queue.DeadLetterQueue, durable: true, exclusive: false, autoDelete: false, cancellationToken: cancellationToken);
        await channel.QueueBindAsync(queue.DeadLetterQueue, DeadLetterExchange, queue.DeadLetterQueue, cancellationToken: cancellationToken);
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

/// <summary>
/// Une file consommée par Order : l'exchange et les routing keys qui la remplissent, sa file
/// .retry et sa DLQ, nommées d'après elle.
/// </summary>
public record QueueRoute(string Name, string Exchange, IReadOnlyList<string> RoutingKeys)
{
    public string RetryQueue => Name + ".retry";

    public string DeadLetterQueue => Name + ".dlq";
}
