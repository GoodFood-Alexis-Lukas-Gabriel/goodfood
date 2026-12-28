using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SagaOrchestrator.Domain;
using SagaOrchestrator.Messaging;
using static SagaOrchestrator.Tests.SagaScenario;

namespace SagaOrchestrator.Tests;

/// <summary>Ce que les pods ont fait de chaque événement, vu par le test.</summary>
public class HandledSteps
{
    private readonly ConcurrentQueue<(Guid EventId, SagaStep Step)> _steps = new();

    /// <summary>Le pod s'arrête après avoir enregistré cet événement, avant de l'acquitter.</summary>
    public Guid? StopBeforeAckOf { get; init; }

    public void Record(Guid eventId, SagaStep step) => _steps.Enqueue((eventId, step));

    public SagaStep? For(Guid eventId) => _steps.Where(s => s.EventId == eventId).Select(s => s.Step).FirstOrDefault();
}

/// <summary>Le vrai traitement des événements, observé par le test.</summary>
public class ObservedEventHandler(SagaEventHandler handler, HandledSteps steps) : ISagaEventHandler
{
    public async Task<SagaStep> HandleAsync(MessageEnvelope envelope, CancellationToken cancellationToken)
    {
        var step = await handler.HandleAsync(envelope, cancellationToken);
        steps.Record(envelope.EventId, step);
        if (steps.StopBeforeAckOf == envelope.EventId)
        {
            // L'état est enregistré ; le pod s'arrête avant l'acquittement, et le message reste à RabbitMQ.
            await Task.Delay(System.Threading.Timeout.Infinite, cancellationToken);
        }

        return step;
    }
}

/// <summary>
/// Reprise après le redémarrage d'un pod, redelivery de RabbitMQ et deux pods en même temps, sur
/// un vrai PostgreSQL et un vrai RabbitMQ (Docker requis).
/// </summary>
[Trait("Category", "Integration")]
public class SagaPodTests(SagaTestBroker broker) : IClassFixture<SagaTestBroker>
{
    // Pas de nouvel essai pendant le test : seul le redémarrage peut renvoyer une commande.
    private static readonly Dictionary<string, string> NoRetryDuringTest = new() { ["Saga:StepTimeout"] = "00:01:00" };

    private static readonly Dictionary<string, string> WithoutBroker = new(NoRetryDuringTest) { ["RabbitMq:Enabled"] = "false" };

    // Laisse aux pods le temps d'envoyer une commande de trop, s'ils devaient le faire.
    private static readonly TimeSpan Settle = TimeSpan.FromSeconds(1);

    private SagaPod Pod(IReadOnlyDictionary<string, string>? settings = null, HandledSteps? steps = null) =>
        new(broker, settings, steps is null ? null : services =>
        {
            services.AddSingleton(steps);
            services.AddScoped<SagaEventHandler>();
            services.AddScoped<ISagaEventHandler, ObservedEventHandler>();
        });

    /// <summary>Un pod sans RabbitMQ enregistre l'OrderPlaced, puis s'arrête : InitiatePayment reste dans l'outbox.</summary>
    private async Task<Guid> PlacedOrderLeftInTheOutboxAsync()
    {
        var orderId = Guid.NewGuid();
        await using (var stopped = Pod(WithoutBroker).Start())
        {
            await using var scope = stopped.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ISagaEventHandler>().HandleAsync(OrderPlaced(orderId), CancellationToken.None);
        }

        await using var db = broker.NewDbContext();
        Assert.True(await db.OutboxMessages.AnyAsync(m => m.OrderId == orderId && m.PublishedAt == null));
        return orderId;
    }

    [Fact]
    public async Task An_event_redelivered_after_a_pod_stopped_before_its_ack_asks_for_one_payment()
    {
        var orderId = Guid.NewGuid();
        var placed = OrderPlaced(orderId);

        await using (var stoppingPod = Pod(NoRetryDuringTest, new HandledSteps { StopBeforeAckOf = placed.EventId }).Start())
        {
            await broker.PublishAsync(placed, "order.placed");
            await broker.CommandAsync(orderId, SagaMessages.InitiatePayment);
        }

        // RabbitMQ redonne le message non acquitté au pod suivant.
        var restartedSteps = new HandledSteps();
        await using var restarted = Pod(NoRetryDuringTest, restartedSteps).Start();
        var redelivered = await EventuallyAsync(() => Task.FromResult(restartedSteps.For(placed.EventId)), "OrderPlaced redonné au pod relancé");
        await Task.Delay(Settle);

        Assert.Equal(StepOutcome.Ignored, redelivered.Outcome);
        Assert.Contains("même eventId", redelivered.Reason);
        Assert.Single(broker.CommandsFor(orderId, SagaMessages.InitiatePayment));

        // La Saga continue sur le pod relancé.
        await broker.PublishAsync(PaymentAuthorized(orderId), "payment.authorized");
        await broker.CommandAsync(orderId, SagaMessages.CreateDelivery);
    }

    [Fact]
    public async Task A_restarted_pod_sends_the_commands_left_in_the_outbox_and_goes_on()
    {
        var orderId = await PlacedOrderLeftInTheOutboxAsync();

        await using var restarted = Pod(NoRetryDuringTest).Start();
        await broker.CommandAsync(orderId, SagaMessages.InitiatePayment);
        await broker.PublishAsync(PaymentAuthorized(orderId), "payment.authorized");
        await broker.CommandAsync(orderId, SagaMessages.CreateDelivery);
        await Task.Delay(Settle);

        Assert.Single(broker.CommandsFor(orderId, SagaMessages.InitiatePayment));
        Assert.Single(broker.CommandsFor(orderId, SagaMessages.CreateDelivery));
        Assert.Equal(SagaState.DeliveryPending, (await broker.SagaAsync(orderId))!.State);
    }

    [Fact]
    public async Task A_deadline_passed_while_no_pod_was_running_is_handled_after_the_restart()
    {
        var orderId = await PlacedOrderLeftInTheOutboxAsync();
        await using (var db = broker.NewDbContext())
        {
            // Le délai est passé pendant l'arrêt.
            await db.Sagas.Where(s => s.OrderId == orderId)
                .ExecuteUpdateAsync(s => s.SetProperty(saga => saga.Deadline, DateTimeOffset.UtcNow.AddSeconds(-1)));
        }

        await using var restarted = Pod(NoRetryDuringTest).Start();
        var first = await broker.CommandAsync(orderId, SagaMessages.InitiatePayment);
        var retry = await broker.CommandAsync(orderId, SagaMessages.InitiatePayment, count: 2);

        Assert.Equal(first.EventId, retry.EventId);
        Assert.Equal(2, (await broker.SagaAsync(orderId))!.Attempt);
    }

    [Fact]
    public async Task Two_pods_sharing_the_same_sagas_send_each_command_once_per_attempt()
    {
        await using var podA = Pod().Start();
        await using var podB = Pod().Start();
        var orders = Enumerable.Range(0, 10).Select(_ => Guid.NewGuid()).ToList();

        // Chaque OrderPlaced est publié deux fois : les deux pods le reçoivent en même temps.
        foreach (var placed in orders.Select(orderId => OrderPlaced(orderId)))
        {
            await broker.PublishAsync(placed, "order.placed");
            await broker.PublishAsync(placed, "order.placed");
        }

        // Personne ne répond : les deux pods relèvent les mêmes délais, jusqu'à l'annulation.
        foreach (var orderId in orders)
        {
            await broker.CommandAsync(orderId, SagaMessages.CancelOrder);
        }

        await Task.Delay(Settle);
        Assert.All(orders, orderId =>
        {
            var payments = broker.CommandsFor(orderId, SagaMessages.InitiatePayment);
            Assert.Equal(SagaPod.MaxAttempts, payments.Count);
            Assert.Single(payments.Select(p => p.EventId).Distinct());
            Assert.Single(broker.CommandsFor(orderId, SagaMessages.CancelOrder));
        });
    }
}
