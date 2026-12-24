using SagaOrchestrator.Domain;

namespace SagaOrchestrator.Tests;

/// <summary>Machine d'état de la Saga, sans base ni RabbitMQ (docs/saga-state-machine.md).</summary>
public class OrderSagaTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 12, 30, 0, TimeSpan.Zero);
    private static readonly SagaTimeouts Timeouts = new();
    private static readonly Guid PaymentId = Guid.Parse("7c1d0000-0000-4000-8000-000000000001");
    private static readonly Guid DeliveryId = Guid.Parse("d1e10000-0000-4000-8000-000000000001");

    private static readonly PlacedOrder Placed = new(
        OrderId: Guid.Parse("0194f3a2-5b00-7c11-8d22-4e5f6a7b8c90"),
        CorrelationId: "c0a8012e-demo-parcours-1",
        CustomerId: "6f1c2a9e-0b7d-4c55-9a51-3d2f8e7b1c40",
        RestaurantId: Guid.Parse("0b6f1c2a-0001-4000-8000-000000000001"),
        Amount: 27.30m,
        Currency: "EUR",
        Delivery: new DeliveryRequest
        {
            RestaurantName = "GoodFood Lille Centre",
            PickupAddress = new PostalAddress("12 rue Faidherbe", null, "Lille", null),
            DeliveryAddress = new PostalAddress("8 place du Théâtre", "59800", "Lille", "FR", "3e étage"),
        });

    private static OrderSaga Started() => OrderSaga.Start(Placed, Now, Timeouts).Saga;

    private static OrderSaga Paid()
    {
        var saga = Started();
        saga.OnPaymentAuthorized(PaymentId, Now, Timeouts);
        return saga;
    }

    private static OrderSaga InDelivery()
    {
        var saga = Paid();
        saga.OnDeliveryCreated(DeliveryId, Now, Timeouts);
        return saga;
    }

    /// <summary>Le moment où le délai de l'étape en cours vient d'expirer.</summary>
    private static DateTimeOffset AfterDeadline(OrderSaga saga) => saga.Deadline!.Value;

    private static void AssertIgnored(SagaStep step, SagaState unchanged)
    {
        Assert.Equal(StepOutcome.Ignored, step.Outcome);
        Assert.Equal(unchanged, step.To);
        Assert.Empty(step.Commands);
    }

    // --- Flux nominal -------------------------------------------------------------------

    [Fact]
    public void Order_placed_starts_the_saga_and_asks_for_the_payment()
    {
        var (saga, step) = OrderSaga.Start(Placed, Now, Timeouts);

        Assert.Equal(SagaState.PaymentPending, saga.State);
        Assert.Null(step.From);
        var payment = Assert.IsType<InitiatePayment>(Assert.Single(step.Commands));
        Assert.Equal((27.30m, "EUR"), (payment.Amount, payment.Currency));
        Assert.Equal(saga.PendingCommandId, payment.CommandId);
        Assert.Equal(1, saga.Attempt);
        Assert.Equal(Now + Timeouts.StepTimeout, saga.Deadline);
    }

    [Fact]
    public void An_authorized_payment_asks_delivery_for_a_mission_with_the_order_addresses()
    {
        var saga = Started();

        var step = saga.OnPaymentAuthorized(PaymentId, Now, Timeouts);

        Assert.Equal((SagaState.PaymentPending, SagaState.DeliveryPending), (step.From!.Value, step.To));
        var delivery = Assert.IsType<CreateDelivery>(Assert.Single(step.Commands));
        Assert.Equal(Placed.CustomerId, delivery.CustomerId);
        Assert.Equal(Placed.RestaurantId, delivery.RestaurantId);
        Assert.Equal(Placed.Delivery, delivery.Delivery);
        Assert.Equal(PaymentId, saga.PaymentId);
        Assert.Equal(Now + Timeouts.StepTimeout, saga.Deadline);
    }

    [Fact]
    public void A_created_mission_waits_for_the_courier_with_the_delivery_timeout()
    {
        var saga = Paid();

        var step = saga.OnDeliveryCreated(DeliveryId, Now, Timeouts);

        Assert.Equal(SagaState.InDelivery, step.To);
        Assert.Empty(step.Commands);
        Assert.Equal(DeliveryId, saga.DeliveryId);
        Assert.Null(saga.PendingCommandId);
        Assert.Equal(Now + Timeouts.DeliveryTimeout, saga.Deadline);
    }

    [Fact]
    public void A_completed_delivery_completes_the_order()
    {
        var saga = InDelivery();

        var step = saga.OnDeliveryCompleted(DeliveryId, Now);

        Assert.Equal(SagaState.Completed, step.To);
        Assert.IsType<CompleteOrder>(Assert.Single(step.Commands));
        Assert.Null(saga.Deadline);
        Assert.Null(saga.FailureReason);
    }

    // --- Échecs -------------------------------------------------------------------------

    [Fact]
    public void A_failed_payment_cancels_the_order()
    {
        var saga = Started();

        var step = saga.OnPaymentFailed(PaymentId, "DECLINED", "card_declined", Now);

        Assert.Equal(SagaState.Cancelled, step.To);
        var cancel = Assert.IsType<CancelOrder>(Assert.Single(step.Commands));
        Assert.Equal(SagaFailures.PaymentFailed, cancel.Reason);
        Assert.Equal(SagaFailures.PaymentFailed, saga.FailureReason);
        Assert.Equal("DECLINED : card_declined", saga.FailureDetail);
        Assert.Null(saga.Deadline);
    }

    [Fact]
    public void A_failed_delivery_needs_a_person_and_sends_nothing()
    {
        var saga = Paid();

        var step = saga.OnDeliveryFailed("ADDRESS_OUT_OF_AREA", Now);

        Assert.Equal(SagaState.ManualIntervention, step.To);
        Assert.Empty(step.Commands);
        Assert.Equal(SagaFailures.DeliveryFailed, saga.FailureReason);
        Assert.Equal("ADDRESS_OUT_OF_AREA", saga.FailureDetail);
    }

    // --- Délais (APP-14) ----------------------------------------------------------------

    [Fact]
    public void Nothing_happens_before_the_deadline()
    {
        var saga = Started();

        var step = saga.OnDeadline(saga.Deadline!.Value.AddTicks(-1), Timeouts);

        AssertIgnored(step, SagaState.PaymentPending);
        Assert.Equal(1, saga.Attempt);
    }

    [Fact]
    public void A_silent_payment_gets_the_same_command_again_then_the_order_is_cancelled()
    {
        var (saga, start) = OrderSaga.Start(Placed, Now, Timeouts);
        var firstCommandId = Assert.Single(start.Commands).CommandId;

        var second = saga.OnDeadline(AfterDeadline(saga), Timeouts);
        var third = saga.OnDeadline(AfterDeadline(saga), Timeouts);
        var last = saga.OnDeadline(AfterDeadline(saga), Timeouts);

        Assert.All([second, third], retry =>
        {
            Assert.Equal(StepOutcome.Retried, retry.Outcome);
            var resent = Assert.IsType<InitiatePayment>(Assert.Single(retry.Commands));
            Assert.Equal(firstCommandId, resent.CommandId);
        });
        Assert.Equal(SagaState.Cancelled, last.To);
        Assert.Equal(SagaFailures.PaymentTimeout, Assert.IsType<CancelOrder>(Assert.Single(last.Commands)).Reason);
        Assert.Null(saga.Deadline);
    }

    [Fact]
    public void A_payment_authorized_after_a_timeout_cancellation_needs_a_person()
    {
        var saga = Started();
        for (var attempt = 1; attempt <= Timeouts.MaxAttempts; attempt++)
        {
            saga.OnDeadline(AfterDeadline(saga), Timeouts);
        }

        var step = saga.OnPaymentAuthorized(PaymentId, Now, Timeouts);

        Assert.Equal((SagaState.Cancelled, SagaState.ManualIntervention), (step.From!.Value, step.To));
        Assert.Empty(step.Commands);
        Assert.Equal(SagaFailures.PaidAfterCancellation, saga.FailureReason);
        Assert.Equal(SagaFailures.PaymentTimeout, saga.FailureDetail);
        Assert.Equal(PaymentId, saga.PaymentId);
    }

    [Fact]
    public void A_silent_delivery_gets_the_same_command_again_then_needs_a_person()
    {
        var saga = Started();
        var paid = saga.OnPaymentAuthorized(PaymentId, Now, Timeouts);
        var firstCommandId = Assert.Single(paid.Commands).CommandId;

        var retries = new List<SagaStep>();
        for (var attempt = 2; attempt <= Timeouts.MaxAttempts; attempt++)
        {
            retries.Add(saga.OnDeadline(AfterDeadline(saga), Timeouts));
        }
        var last = saga.OnDeadline(AfterDeadline(saga), Timeouts);

        Assert.All(retries, retry => Assert.Equal(firstCommandId, Assert.IsType<CreateDelivery>(Assert.Single(retry.Commands)).CommandId));
        Assert.Equal(SagaState.ManualIntervention, last.To);
        Assert.Equal(SagaFailures.DeliveryTimeout, saga.FailureReason);
    }

    [Fact]
    public void A_delivery_never_confirmed_needs_a_person()
    {
        var saga = InDelivery();

        var tooEarly = saga.OnDeadline(Now + Timeouts.DeliveryTimeout - TimeSpan.FromSeconds(1), Timeouts);
        var late = saga.OnDeadline(Now + Timeouts.DeliveryTimeout, Timeouts);

        AssertIgnored(tooEarly, SagaState.InDelivery);
        Assert.Equal(SagaState.ManualIntervention, late.To);
        Assert.Equal(SagaFailures.DeliveryNotConfirmed, saga.FailureReason);
    }

    // --- Doublons, retards et désordre (APP-15) -----------------------------------------

    [Fact]
    public void A_duplicate_payment_authorized_does_not_ask_for_a_second_delivery()
    {
        var saga = Paid();

        AssertIgnored(saga.OnPaymentAuthorized(PaymentId, Now, Timeouts), SagaState.DeliveryPending);
    }

    [Fact]
    public void A_late_payment_failed_does_not_cancel_a_paid_order()
    {
        var saga = Paid();

        AssertIgnored(saga.OnPaymentFailed(PaymentId, "UNAVAILABLE", "timeout", Now), SagaState.DeliveryPending);
        Assert.Null(saga.FailureReason);
    }

    [Fact]
    public void Delivery_events_before_the_payment_are_ignored()
    {
        var saga = Started();

        AssertIgnored(saga.OnDeliveryCreated(DeliveryId, Now, Timeouts), SagaState.PaymentPending);
        AssertIgnored(saga.OnDeliveryCompleted(DeliveryId, Now), SagaState.PaymentPending);
        AssertIgnored(saga.OnDeliveryFailed("ADDRESS_OUT_OF_AREA", Now), SagaState.PaymentPending);
    }

    [Fact]
    public void Delivery_completed_before_delivery_created_gives_the_same_end()
    {
        var inOrder = Paid();
        inOrder.OnDeliveryCreated(DeliveryId, Now, Timeouts);
        inOrder.OnDeliveryCompleted(DeliveryId, Now);

        var reversed = Paid();
        var completed = reversed.OnDeliveryCompleted(DeliveryId, Now);
        var created = reversed.OnDeliveryCreated(DeliveryId, Now, Timeouts);

        Assert.IsType<CompleteOrder>(Assert.Single(completed.Commands));
        AssertIgnored(created, SagaState.Completed);
        Assert.Equal((inOrder.State, inOrder.DeliveryId, inOrder.Deadline), (reversed.State, reversed.DeliveryId, reversed.Deadline));
    }

    [Fact]
    public void A_finished_saga_ignores_every_event_and_deadline()
    {
        var saga = InDelivery();
        saga.OnDeliveryCompleted(DeliveryId, Now);

        AssertIgnored(saga.OnPaymentAuthorized(PaymentId, Now, Timeouts), SagaState.Completed);
        AssertIgnored(saga.OnPaymentFailed(PaymentId, "DECLINED", "late", Now), SagaState.Completed);
        AssertIgnored(saga.OnDeliveryCreated(DeliveryId, Now, Timeouts), SagaState.Completed);
        AssertIgnored(saga.OnDeliveryFailed("late", Now), SagaState.Completed);
        AssertIgnored(saga.OnDeliveryCompleted(DeliveryId, Now), SagaState.Completed);
        AssertIgnored(saga.OnDeadline(Now.AddDays(1), Timeouts), SagaState.Completed);
    }

    [Fact]
    public void A_saga_waiting_for_a_person_does_not_move_on_its_own()
    {
        var saga = Paid();
        saga.OnDeliveryFailed("ADDRESS_OUT_OF_AREA", Now);

        AssertIgnored(saga.OnDeliveryCreated(DeliveryId, Now, Timeouts), SagaState.ManualIntervention);
        AssertIgnored(saga.OnDeliveryCompleted(DeliveryId, Now), SagaState.ManualIntervention);
        AssertIgnored(saga.OnPaymentAuthorized(PaymentId, Now, Timeouts), SagaState.ManualIntervention);
        Assert.Equal(SagaFailures.DeliveryFailed, saga.FailureReason);
    }

    [Fact]
    public void Each_new_command_gets_its_own_event_id()
    {
        var (saga, start) = OrderSaga.Start(Placed, Now, Timeouts);
        var paid = saga.OnPaymentAuthorized(PaymentId, Now, Timeouts);
        saga.OnDeliveryCreated(DeliveryId, Now, Timeouts);
        var completed = saga.OnDeliveryCompleted(DeliveryId, Now);

        var commandIds = new[] { start, paid, completed }.Select(step => Assert.Single(step.Commands).CommandId);

        Assert.Equal(3, commandIds.Distinct().Count());
    }
}
