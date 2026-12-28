using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;
using SagaOrchestrator.Data;
using SagaOrchestrator.Observability;

namespace SagaOrchestrator.Messaging;

/// <summary>
/// Publie les commandes de l'outbox, comme Order Service publie les siennes. Chaque lot est lu
/// avec un verrou « FOR UPDATE SKIP LOCKED » : avec plusieurs pods, deux publieurs ne prennent
/// jamais le même message. Un message n'est marqué publié qu'après la confirmation du broker ;
/// si le pod tombe entre les deux, il repart au passage suivant (doublon possible, que
/// l'idempotence des destinataires absorbe).
/// <para>
/// Différence avec Order : la publication est « mandatory ». Une commande est adressée à un
/// seul service, par un exchange direct qui jette en silence ce qu'aucune file n'attend. Si le
/// service n'a pas encore déclaré sa file, le broker rend le message : il reste dans l'outbox
/// et repart au passage suivant, au lieu d'être perdu. Jusque-là, sa destination est mise de
/// côté : ses autres messages ne sont pas essayés, et ils ne retiennent pas ceux des services
/// présents (GF-115).
/// </para>
/// </summary>
public class OutboxPublisher(
    IServiceScopeFactory scopes,
    RabbitMqConnection broker,
    RabbitMqOptions options,
    TimeProvider clock,
    SagaMetrics metrics,
    ILogger<OutboxPublisher> logger) : BackgroundService
{
    public const int BatchSize = 20;

    private IChannel? _channel;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await PublishPendingAsync(stoppingToken);
                await Task.Delay(options.OutboxPollMilliseconds, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error)
            {
                // Broker ou base injoignable : les messages restent dans l'outbox, rien n'est perdu.
                logger.LogWarning(error, "Publication de l'outbox impossible, nouvel essai dans {Delay} ms", options.ReconnectDelayMilliseconds);
                await DropChannelAsync();
                await Task.Delay(options.ReconnectDelayMilliseconds, stoppingToken);
            }
        }
    }

    /// <summary>Un passage : publie, lot par lot, tous les messages en attente dont la destination est présente.</summary>
    public async Task PublishPendingAsync(CancellationToken cancellationToken)
    {
        var absentDestinations = new HashSet<string>();
        bool moreMayWait;
        do
        {
            moreMayWait = await PublishBatchAsync(absentDestinations, cancellationToken);
        }
        while (moreMayWait);
    }

    /// <summary>
    /// Publie un lot, sans les messages des destinations absentes, et complète leur liste.
    /// Renvoie vrai si le lot était plein : d'autres messages attendent peut-être.
    /// </summary>
    private async Task<bool> PublishBatchAsync(HashSet<string> absentDestinations, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SagaDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var pending = await db.OutboxMessages
            .FromSql($"""
                SELECT * FROM outbox_messages
                WHERE published_at IS NULL AND routing_key <> ALL({absentDestinations.ToArray()})
                ORDER BY occurred_at LIMIT {BatchSize} FOR UPDATE SKIP LOCKED
                """)
            .ToListAsync(cancellationToken);

        if (pending.Count == 0)
        {
            return false;
        }

        var channel = await GetChannelAsync(cancellationToken);
        foreach (var message in pending)
        {
            if (absentDestinations.Contains(message.RoutingKey))
            {
                continue; // Un message de ce lot vient d'être rendu par la même destination.
            }

            var envelope = message.Envelope();
            try
            {
                // Avec les confirmations activées, l'appel attend l'accusé du broker et lève une erreur s'il refuse.
                await channel.BasicPublishAsync(
                    message.Exchange,
                    message.RoutingKey,
                    mandatory: true,
                    RabbitMqTopology.Properties(envelope),
                    envelope.ToUtf8Bytes(),
                    cancellationToken);
            }
            catch (PublishReturnException)
            {
                absentDestinations.Add(message.RoutingKey);
                logger.LogWarning(
                    "{EventType} {EventId} sans destinataire ({RoutingKey}) : le service n'a pas déclaré sa file, ses commandes attendent le passage suivant",
                    envelope.EventType, envelope.EventId, message.RoutingKey);
                continue;
            }

            message.MarkPublished(clock.GetUtcNow());
            metrics.MessagePublished(envelope.EventType);
            logger.LogInformation(
                "{EventType} envoyé : eventId {EventId}, commande {OrderId}, corrélation {CorrelationId}",
                envelope.EventType, envelope.EventId, envelope.OrderId, envelope.CorrelationId);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return pending.Count == BatchSize;
    }

    private async Task<IChannel> GetChannelAsync(CancellationToken cancellationToken)
    {
        if (_channel is { IsOpen: true })
        {
            return _channel;
        }

        var connection = await broker.GetAsync(cancellationToken);
        _channel = await connection.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
            cancellationToken);
        await RabbitMqTopology.DeclareAsync(_channel, options.RetryDelay, cancellationToken);
        return _channel;
    }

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
