using Microsoft.Extensions.DependencyInjection;
using SagaOrchestrator.Domain;
using SagaOrchestrator.Messaging;
using static SagaOrchestrator.Tests.SagaScenario;

namespace SagaOrchestrator.Tests;

/// <summary>Un événement dont le traitement dure jusqu'à ce que le test le libère (base lente…).</summary>
public class HeldEvent(MessageEnvelope envelope)
{
    private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _deliveries;

    public MessageEnvelope Envelope => envelope;

    /// <summary>Nombre de fois où RabbitMQ l'a donné à la Saga.</summary>
    public int Deliveries => _deliveries;

    public Task HoldAsync(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _deliveries);
        return _released.Task.WaitAsync(cancellationToken);
    }

    public void Release() => _released.SetResult();
}

/// <summary>Le vrai traitement des événements, qui attend le test avant celui qu'il retient.</summary>
public class HoldingEventHandler(SagaEventHandler handler, HeldEvent held) : ISagaEventHandler
{
    public async Task<SagaStep> HandleAsync(MessageEnvelope envelope, CancellationToken cancellationToken)
    {
        if (envelope.EventId == held.Envelope.EventId)
        {
            await held.HoldAsync(cancellationToken);
        }

        return await handler.HandleAsync(envelope, cancellationToken);
    }
}

/// <summary>
/// Reprise après une coupure de RabbitMQ, sur un vrai PostgreSQL et un vrai RabbitMQ (Docker
/// requis). Le broker n'est partagé avec aucune autre classe de tests : celle-ci l'arrête.
/// </summary>
[Trait("Category", "Integration")]
public class SagaReconnectionTests(SagaTestBroker broker) : IClassFixture<SagaTestBroker>
{
    // Pas de nouvel essai pendant le test : seule la reprise peut envoyer une commande.
    private static readonly Dictionary<string, string> NoRetryDuringTest = new() { ["Saga:StepTimeout"] = "00:01:00" };

    // Laisse au publieur le temps d'essayer d'envoyer pendant la coupure.
    private static readonly TimeSpan OutageDuration = TimeSpan.FromSeconds(1);

    [Fact]
    public async Task After_a_broker_outage_the_saga_sends_the_waiting_command_and_listens_again()
    {
        await using var pod = new SagaPod(broker, NoRetryDuringTest).Start();
        // La Saga écoute déjà avant la coupure : ce n'est pas son premier démarrage que le test regarde.
        var placedBefore = Guid.NewGuid();
        await broker.PublishAsync(OrderPlaced(placedBefore), "order.placed");
        await broker.CommandAsync(placedBefore, SagaMessages.InitiatePayment);

        await broker.StopRabbitMqAsync();
        var waiting = Guid.NewGuid();
        await PlaceWithoutRabbitMqAsync(pod, waiting);
        await Task.Delay(OutageDuration);
        await broker.StartRabbitMqAsync();
        await broker.CommandAsync(waiting, SagaMessages.InitiatePayment);

        var placedAfter = Guid.NewGuid();
        await broker.PublishAsync(OrderPlaced(placedAfter), "order.placed");
        await broker.CommandAsync(placedAfter, SagaMessages.InitiatePayment);
    }

    [Fact]
    public async Task A_broker_outage_while_an_event_is_being_handled_leaves_no_command_stuck_and_the_saga_listening()
    {
        var beingHandled = Guid.NewGuid();
        var payment = new HeldEvent(PaymentAuthorized(beingHandled));
        await using var pod = new SagaPod(broker, NoRetryDuringTest, services =>
        {
            services.AddSingleton(payment);
            services.AddScoped<SagaEventHandler>();
            services.AddScoped<ISagaEventHandler, HoldingEventHandler>();
        }).Start();
        await broker.PublishAsync(OrderPlaced(beingHandled), "order.placed");
        await broker.CommandAsync(beingHandled, SagaMessages.InitiatePayment);
        // Le client annonce la coupure à un canal après l'autre, et attend chaque fois la fin du traitement
        // en cours : le publieur ne l'apprend donc qu'à la fin de celui-ci.
        await broker.PublishAsync(payment.Envelope, "payment.authorized");
        await EventuallyAsync(() => Task.FromResult(payment.Deliveries == 1 ? "en cours" : null), "traitement en cours");

        await broker.StopRabbitMqAsync();
        var waiting = Guid.NewGuid();
        await PlaceWithoutRabbitMqAsync(pod, waiting);
        await Task.Delay(OutageDuration);
        await broker.StartRabbitMqAsync();
        // Le message non acquitté est redonné : la Saga a ouvert sa nouvelle connexion avant la fin du traitement.
        await EventuallyAsync(() => Task.FromResult(payment.Deliveries >= 2 ? "redonné" : null), "PaymentAuthorized redonné à la Saga");
        payment.Release();

        await broker.CommandAsync(waiting, SagaMessages.InitiatePayment);
        var placedAfter = Guid.NewGuid();
        await broker.PublishAsync(OrderPlaced(placedAfter), "order.placed");
        await broker.CommandAsync(placedAfter, SagaMessages.InitiatePayment);
    }

    /// <summary>Traite OrderPlaced sans passer par la file : sa commande InitiatePayment attend dans l'outbox.</summary>
    private static async Task PlaceWithoutRabbitMqAsync(SagaPod pod, Guid orderId)
    {
        await using var scope = pod.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ISagaEventHandler>().HandleAsync(OrderPlaced(orderId), CancellationToken.None);
    }
}
