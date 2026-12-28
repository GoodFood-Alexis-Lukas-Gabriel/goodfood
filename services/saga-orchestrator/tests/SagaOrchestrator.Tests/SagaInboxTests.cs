using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SagaOrchestrator.Domain;
using SagaOrchestrator.Messaging;
using static SagaOrchestrator.Tests.SagaScenario;

namespace SagaOrchestrator.Tests;

/// <summary>
/// L'inbox de la Saga, sur un vrai PostgreSQL (Docker requis) : un même eventId n'est traité
/// qu'une fois, même par deux consommateurs en même temps.
/// </summary>
[Trait("Category", "Integration")]
public class SagaInboxTests(PostgresSagaDatabase database) : IClassFixture<PostgresSagaDatabase>
{
    private const string AlreadyProcessed = "même eventId";

    /// <summary>Un consommateur : son propre contexte, donc sa propre connexion, comme un pod.</summary>
    private async Task<SagaStep> HandleAsync(MessageEnvelope envelope)
    {
        await using var db = database.NewDbContext();
        var handler = new SagaEventHandler(db, TimeProvider.System, Options.Create(new SagaTimeouts()), NullLogger<SagaEventHandler>.Instance);
        return await handler.HandleAsync(envelope, CancellationToken.None);
    }

    private async Task<int> OutboxCountAsync(Guid orderId, string eventType)
    {
        await using var db = database.NewDbContext();
        return await db.OutboxMessages.CountAsync(m => m.OrderId == orderId && m.EventType == eventType);
    }

    private async Task<Guid> PlacedOrderAsync()
    {
        var orderId = Guid.NewGuid();
        await HandleAsync(OrderPlaced(orderId));
        return orderId;
    }

    [Fact]
    public async Task An_event_handled_again_with_the_same_event_id_is_ignored_and_sends_nothing()
    {
        var orderId = await PlacedOrderAsync();
        var authorized = PaymentAuthorized(orderId);

        var first = await HandleAsync(authorized);
        var again = await HandleAsync(authorized);

        Assert.Equal(StepOutcome.Moved, first.Outcome);
        Assert.Equal(StepOutcome.Ignored, again.Outcome);
        Assert.Contains(AlreadyProcessed, again.Reason);
        Assert.Equal(1, await OutboxCountAsync(orderId, SagaMessages.CreateDelivery));
    }

    [Fact]
    public async Task The_received_event_id_is_kept_with_the_new_state()
    {
        var orderId = await PlacedOrderAsync();
        var authorized = PaymentAuthorized(orderId);

        await HandleAsync(authorized);

        await using var db = database.NewDbContext();
        var processed = await db.ProcessedMessages.SingleAsync(m => m.EventId == authorized.EventId);
        Assert.Equal((SagaMessages.PaymentAuthorized, orderId), (processed.EventType, processed.OrderId));
    }

    [Fact]
    public async Task A_refused_event_is_not_kept_and_leaves_the_saga_unchanged()
    {
        var orderId = await PlacedOrderAsync();
        var withoutPaymentId = Event(SagaMessages.PaymentAuthorized, orderId, new { });

        await Assert.ThrowsAsync<MessageRejectedException>(() => HandleAsync(withoutPaymentId));

        await using var db = database.NewDbContext();
        Assert.False(await db.ProcessedMessages.AnyAsync(m => m.EventId == withoutPaymentId.EventId));
        Assert.Equal(SagaState.PaymentPending, (await db.Sagas.SingleAsync(s => s.OrderId == orderId)).State);
    }

    // Plusieurs commandes pour que les deux traitements se chevauchent vraiment au moins une fois.
    private const int Rounds = 10;

    [Fact]
    public async Task Two_consumers_handling_the_same_payment_authorized_at_once_ask_for_one_delivery()
    {
        for (var round = 0; round < Rounds; round++)
        {
            var orderId = await PlacedOrderAsync();
            var authorized = PaymentAuthorized(orderId);

            var steps = await Task.WhenAll(HandleAsync(authorized), HandleAsync(authorized));

            Assert.Single(steps, step => step.Outcome == StepOutcome.Moved);
            Assert.Single(steps, step => step.Outcome == StepOutcome.Ignored);
            Assert.Equal(1, await OutboxCountAsync(orderId, SagaMessages.CreateDelivery));
        }
    }

    [Fact]
    public async Task Two_different_events_for_the_same_saga_at_once_are_handled_one_after_the_other()
    {
        for (var round = 0; round < Rounds; round++)
        {
            var orderId = await PlacedOrderAsync();

            // Payment a publié deux fois le même paiement (reprise après un crash) : deux eventId.
            // Sans le verrou de la ligne, les deux liraient PAYMENT_PENDING et demanderaient chacun une livraison.
            var steps = await Task.WhenAll(HandleAsync(PaymentAuthorized(orderId)), HandleAsync(PaymentAuthorized(orderId)));

            Assert.Single(steps, step => step.Outcome == StepOutcome.Moved);
            Assert.Equal(1, await OutboxCountAsync(orderId, SagaMessages.CreateDelivery));
        }
    }

    [Fact]
    public async Task Two_consumers_handling_the_same_order_placed_at_once_start_one_saga_and_one_payment()
    {
        for (var round = 0; round < Rounds; round++)
        {
            var orderId = Guid.NewGuid();
            var placed = OrderPlaced(orderId);

            var steps = await Task.WhenAll(HandleAsync(placed), HandleAsync(placed));

            Assert.Single(steps, step => step.Outcome == StepOutcome.Moved);
            Assert.Equal(1, await OutboxCountAsync(orderId, SagaMessages.InitiatePayment));
        }
    }
}
