using System.Text;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using SagaOrchestrator.Domain;
using SagaOrchestrator.Observability;

namespace SagaOrchestrator.Messaging;

/// <summary>
/// Consomme la file <c>saga-orchestrator.events</c>, comme Order consomme la sienne. Accusé
/// manuel : un message n'est retiré de la file qu'une fois traité, renvoyé en attente, ou mis
/// en DLQ.
/// <list type="bullet">
/// <item>non traitable (JSON illisible, type ou version inconnus, champ manquant, commande sans Saga) : DLQ tout de suite ;</item>
/// <item>erreur passagère : nouvel essai après un délai (file .retry), au plus MaxRetries fois, puis DLQ.</item>
/// </list>
/// Un événement qui ne correspond plus à l'état de la Saga n'est pas une erreur : il est
/// acquitté et tracé (APP-15).
/// <para>
/// Après une coupure du broker, l'écoute recommence sur une nouvelle connexion : RabbitMQ y
/// redonne les messages qu'il n'a pas vu acquitter.
/// </para>
/// </summary>
public class SagaEventConsumer(
    IServiceScopeFactory scopes,
    RabbitMqConnection broker,
    RabbitMqOptions options,
    SagaMetrics metrics,
    ILogger<SagaEventConsumer> logger) : BackgroundService
{
    private IChannel? _channel;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var closeReason = await ConsumeUntilChannelClosesAsync(stoppingToken);
                logger.LogWarning(
                    "Consommation de {Queue} interrompue ({Reason}), reprise dans {Delay} ms",
                    RabbitMqTopology.EventsQueue, closeReason.ReplyText, options.ReconnectDelayMilliseconds);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error)
            {
                logger.LogWarning(error, "Broker injoignable, nouvel essai dans {Delay} ms", options.ReconnectDelayMilliseconds);
            }

            await Task.Delay(options.ReconnectDelayMilliseconds, stoppingToken);
        }
    }

    /// <summary>Écoute la file jusqu'à la fermeture du canal, le plus souvent une coupure du broker, et rend sa raison.</summary>
    private async Task<ShutdownEventArgs> ConsumeUntilChannelClosesAsync(CancellationToken cancellationToken)
    {
        await DropChannelAsync(); // Celui d'avant la coupure, ou d'un démarrage qui a échoué.
        var connection = await broker.GetAsync(cancellationToken);
        // Confirmations : un message recopié dans .retry ou .dlq n'est acquitté qu'une fois la copie confirmée.
        var channel = await connection.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
            cancellationToken);
        _channel = channel;

        // Abonné avant les déclarations : si le canal s'est fermé plus tôt, ce sont elles qui échouent.
        var channelClosed = new TaskCompletionSource<ShutdownEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
        channel.ChannelShutdownAsync += (_, closeReason) =>
        {
            channelClosed.TrySetResult(closeReason);
            return Task.CompletedTask;
        };

        await RabbitMqTopology.DeclareAsync(channel, options.RetryDelay, cancellationToken);
        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 10, global: false, cancellationToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, delivery) => OnMessageAsync(channel, delivery, cancellationToken);
        await channel.BasicConsumeAsync(RabbitMqTopology.EventsQueue, autoAck: false, consumer, cancellationToken);
        logger.LogInformation("Consommation de {Queue} démarrée", RabbitMqTopology.EventsQueue);

        return await channelClosed.Task.WaitAsync(cancellationToken);
    }

    private async Task OnMessageAsync(IChannel channel, BasicDeliverEventArgs delivery, CancellationToken cancellationToken)
    {
        var envelope = MessageEnvelope.TryParse(delivery.Body.Span);
        if (envelope is null)
        {
            await DeadLetterAsync(channel, delivery, "Enveloppe illisible ou incomplète.", cancellationToken);
            return;
        }

        using var scope = logger.BeginScope(new Dictionary<string, object>
        {
            ["EventId"] = envelope.EventId,
            ["EventType"] = envelope.EventType,
            ["OrderId"] = envelope.OrderId,
            ["CorrelationId"] = envelope.CorrelationId,
        });

        try
        {
            await using var handlerScope = scopes.CreateAsyncScope();
            var handler = handlerScope.ServiceProvider.GetRequiredService<ISagaEventHandler>();
            var step = await handler.HandleAsync(envelope, cancellationToken);
            await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, cancellationToken);
            var outcome = step.Outcome == StepOutcome.Ignored ? "already_done" : "applied";
            metrics.MessageHandled(envelope.EventType, outcome);
            metrics.StepTaken(step);
        }
        catch (MessageRejectedException rejected)
        {
            await DeadLetterAsync(channel, delivery, rejected.Message, cancellationToken);
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested)
        {
            var attempts = RetryCount(delivery) + 1;
            if (attempts > options.MaxRetries)
            {
                await DeadLetterAsync(channel, delivery, $"Échec après {options.MaxRetries} nouveaux essais : {error.Message}", cancellationToken);
                return;
            }

            logger.LogWarning(error, "Échec passager, essai {Attempt} sur {MaxRetries} dans {Delay} ms",
                attempts, options.MaxRetries, options.RetryDelayMilliseconds);
            metrics.MessageHandled(envelope.EventType, "retried");
            await RepublishAsync(channel, delivery, "", RabbitMqTopology.RetryQueue,
                new Dictionary<string, object?> { [RabbitMqTopology.RetryCountHeader] = attempts }, cancellationToken);
        }
    }

    private async Task DeadLetterAsync(IChannel channel, BasicDeliverEventArgs delivery, string reason, CancellationToken cancellationToken)
    {
        logger.LogError("Message mis en DLQ ({Queue}) : {Reason}", RabbitMqTopology.DeadLetterQueue, reason);
        metrics.MessageHandled(delivery.BasicProperties.Type ?? "unknown", "dead_lettered");
        await RepublishAsync(channel, delivery, RabbitMqTopology.DeadLetterExchange, RabbitMqTopology.DeadLetterQueue,
            new Dictionary<string, object?> { [RabbitMqTopology.ErrorHeader] = reason }, cancellationToken);
    }

    /// <summary>Recopie le message (corps et propriétés intacts, en-têtes complétés), puis acquitte l'original.</summary>
    private static async Task RepublishAsync(
        IChannel channel,
        BasicDeliverEventArgs delivery,
        string exchange,
        string routingKey,
        Dictionary<string, object?> extraHeaders,
        CancellationToken cancellationToken)
    {
        var properties = new BasicProperties(delivery.BasicProperties)
        {
            Headers = new Dictionary<string, object?>(delivery.BasicProperties.Headers ?? new Dictionary<string, object?>()),
        };
        foreach (var (key, value) in extraHeaders)
        {
            properties.Headers[key] = value;
        }

        await channel.BasicPublishAsync(exchange, routingKey, mandatory: false, properties, delivery.Body, cancellationToken);
        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, cancellationToken);
    }

    /// <summary>Nombre de nouveaux essais déjà faits, lu dans l'en-tête du message.</summary>
    public static int RetryCount(BasicDeliverEventArgs delivery) =>
        delivery.BasicProperties.Headers?.TryGetValue(RabbitMqTopology.RetryCountHeader, out var value) == true
            ? value switch
            {
                int i => i,
                long l => (int)l,
                byte[] text when int.TryParse(Encoding.UTF8.GetString(text), out var parsed) => parsed,
                _ => 0,
            }
            : 0;

    private async Task DropChannelAsync()
    {
        if (_channel is not null)
        {
            await _channel.DisposeAsync();
            _channel = null;
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        await DropChannelAsync();
    }
}
