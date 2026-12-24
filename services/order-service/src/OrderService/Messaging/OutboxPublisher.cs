using Microsoft.EntityFrameworkCore;
using OrderService.Data;
using OrderService.Observability;
using RabbitMQ.Client;

namespace OrderService.Messaging;

/// <summary>
/// Publie les messages de l'outbox. Chaque lot est lu avec un verrou « FOR UPDATE SKIP LOCKED » :
/// avec plusieurs pods (HPA), deux publieurs ne prennent jamais le même message. Un message
/// n'est marqué publié qu'après la confirmation du broker ; si le pod tombe entre les deux,
/// il repart au tour suivant (doublon possible, que l'idempotence des consommateurs absorbe).
/// </summary>
public class OutboxPublisher(
    IServiceScopeFactory scopes,
    RabbitMqConnection broker,
    RabbitMqOptions options,
    TimeProvider clock,
    OrderMetrics metrics,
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
                var published = await PublishPendingAsync(stoppingToken);
                if (published == BatchSize)
                {
                    continue; // D'autres messages attendent : pas de pause.
                }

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

    /// <summary>Publie un lot de messages en attente ; renvoie le nombre de messages publiés.</summary>
    public async Task<int> PublishPendingAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OrderDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var pending = await db.OutboxMessages
            .FromSql($"SELECT * FROM outbox_messages WHERE published_at IS NULL ORDER BY occurred_at LIMIT {BatchSize} FOR UPDATE SKIP LOCKED")
            .ToListAsync(cancellationToken);

        if (pending.Count == 0)
        {
            return 0;
        }

        var channel = await GetChannelAsync(cancellationToken);
        foreach (var message in pending)
        {
            var envelope = message.Envelope();
            // Avec les confirmations activées, l'appel attend l'accusé du broker et lève une erreur s'il refuse.
            await channel.BasicPublishAsync(
                message.Exchange,
                message.RoutingKey,
                mandatory: false,
                RabbitMqTopology.Properties(envelope),
                envelope.ToUtf8Bytes(),
                cancellationToken);
            message.MarkPublished(clock.GetUtcNow());
            metrics.MessagePublished(envelope.EventType);

            logger.LogInformation(
                "{EventType} publié : eventId {EventId}, commande {OrderId}, corrélation {CorrelationId}",
                envelope.EventType, envelope.EventId, envelope.OrderId, envelope.CorrelationId);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return pending.Count;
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
