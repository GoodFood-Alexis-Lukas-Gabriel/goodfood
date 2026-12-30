using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SagaOrchestrator.Data;
using SagaOrchestrator.Domain;
using SagaOrchestrator.Observability;

namespace SagaOrchestrator.Messaging;

/// <summary>
/// Relève les sagas dont le délai d'étape est passé (risque APP-14) et leur applique
/// <see cref="OrderSaga.OnDeadline"/> : nouvel essai de la commande en attente, ou échec de
/// l'étape. Lecture avec « FOR UPDATE SKIP LOCKED » : avec plusieurs pods, chaque Saga en retard
/// n'est traitée que par un seul, et une Saga en cours de traitement d'un événement est laissée
/// pour le tour suivant.
/// </summary>
public class DeadlineWatcher(
    IServiceScopeFactory scopes,
    TimeProvider clock,
    IOptions<SagaTimeouts> timeouts,
    SagaMetrics metrics,
    ILogger<DeadlineWatcher> logger) : BackgroundService
{
    public const int BatchSize = 20;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var handled = await HandleOverdueAsync(stoppingToken);
                if (handled == BatchSize)
                {
                    continue; // D'autres sagas sont en retard : pas de pause.
                }

                await Task.Delay(timeouts.Value.DeadlineCheckInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error)
            {
                logger.LogWarning(error, "Relevé des délais impossible (base injoignable ?), nouvel essai dans {Delay}", timeouts.Value.DeadlineCheckInterval);
                await Task.Delay(timeouts.Value.DeadlineCheckInterval, stoppingToken);
            }
        }
    }

    /// <summary>Traite un lot de sagas en retard ; renvoie leur nombre.</summary>
    public async Task<int> HandleOverdueAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SagaDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var now = clock.GetUtcNow();
        var overdue = await db.Sagas
            .FromSql($"SELECT * FROM order_sagas WHERE deadline <= {now} ORDER BY deadline LIMIT {BatchSize} FOR UPDATE SKIP LOCKED")
            .ToListAsync(cancellationToken);

        var steps = new List<SagaStep>();
        foreach (var saga in overdue)
        {
            var step = saga.OnDeadline(now, timeouts.Value);
            db.OutboxMessages.AddRange(step.Commands.Select(command => OutboxMessage.For(saga, command, now)));
            SagaStepLog.Write(logger, saga, step);
            steps.Add(step);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        // Comptés une fois enregistrés : un lot annulé ne fausse pas les compteurs.
        steps.ForEach(metrics.StepTaken);
        return overdue.Count;
    }
}
