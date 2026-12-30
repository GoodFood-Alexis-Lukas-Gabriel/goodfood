namespace SagaOrchestrator.Domain;

/// <summary>Ce que la Saga retient d'OrderPlaced pour piloter la commande sans lire la base d'Order.</summary>
public sealed record PlacedOrder(
    Guid OrderId,
    string CorrelationId,
    string CustomerId,
    Guid RestaurantId,
    decimal Amount,
    string Currency,
    DeliveryRequest Delivery);

/// <summary>
/// Saga d'une commande : une par <see cref="OrderId"/>, qui est aussi la clé de corrélation de
/// tous les messages. Chaque méthode <c>On…</c> reçoit un fait (événement, délai dépassé) et
/// rend le <see cref="SagaStep"/> à journaliser, avec les commandes à envoyer. Elle ne fait
/// jamais reculer l'état : un fait qui ne correspond plus à l'état est ignoré (APP-15).
/// Diagramme : docs/saga-state-machine.md.
/// </summary>
public class OrderSaga
{
    public Guid OrderId { get; private set; }
    public string CorrelationId { get; private set; } = null!;
    public string CustomerId { get; private set; } = null!;
    public Guid RestaurantId { get; private set; }
    public decimal Amount { get; private set; }
    public string Currency { get; private set; } = null!;
    public DeliveryRequest Delivery { get; private set; } = null!;

    public SagaState State { get; private set; }

    /// <summary>Envoi en cours de la commande de l'étape : 1 au premier envoi, jusqu'à <see cref="SagaTimeouts.MaxAttempts"/>.</summary>
    public int Attempt { get; private set; }

    /// <summary><c>eventId</c> de la commande qui attend sa réponse, repris tel quel à chaque nouvel essai.</summary>
    public Guid? PendingCommandId { get; private set; }

    /// <summary>Moment où l'étape en cours échoue sans réponse. Absent dans un état final.</summary>
    public DateTimeOffset? Deadline { get; private set; }

    public Guid? PaymentId { get; private set; }
    public Guid? DeliveryId { get; private set; }

    /// <summary>Raison de l'échec (<see cref="SagaFailures"/>), dans les états Cancelled et ManualIntervention.</summary>
    public string? FailureReason { get; private set; }

    /// <summary>Détail donné par le service qui a échoué (raison de PaymentFailed ou DeliveryFailed).</summary>
    public string? FailureDetail { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    private OrderSaga()
    {
        // Pour EF Core.
    }

    /// <summary>OrderPlaced reçu : la Saga naît et demande le paiement.</summary>
    public static (OrderSaga Saga, SagaStep Step) Start(PlacedOrder order, DateTimeOffset now, SagaTimeouts timeouts)
    {
        var saga = new OrderSaga
        {
            OrderId = order.OrderId,
            CorrelationId = order.CorrelationId,
            CustomerId = order.CustomerId,
            RestaurantId = order.RestaurantId,
            Amount = order.Amount,
            Currency = order.Currency,
            Delivery = order.Delivery,
            State = SagaState.PaymentPending,
            StartedAt = now,
        };

        var paymentRequest = saga.BeginStep(now, timeouts.StepTimeout, saga.NewInitiatePayment);
        return (saga, SagaStep.Moved(from: null, SagaState.PaymentPending, "OrderPlaced", paymentRequest));
    }

    public SagaStep OnPaymentAuthorized(Guid paymentId, DateTimeOffset now, SagaTimeouts timeouts)
    {
        if (State == SagaState.PaymentPending)
        {
            PaymentId = paymentId;
            var deliveryRequest = BeginStep(now, timeouts.StepTimeout, NewCreateDelivery);
            return MoveTo(SagaState.DeliveryPending, "PaymentAuthorized", deliveryRequest);
        }

        // Annulée (délai dépassé, ou Payment qui se contredit), puis payée quand même : le client
        // est débité pour une commande annulée. Paiement en une fois (D-23) : remboursement à la
        // main. La raison de l'annulation passe dans le détail.
        if (State == SagaState.Cancelled)
        {
            PaymentId = paymentId;
            return Fail(SagaState.ManualIntervention, SagaFailures.PaidAfterCancellation, detail: FailureReason, now, "PaymentAuthorized");
        }

        return SagaStep.Ignored(State, "PaymentAuthorized");
    }

    /// <param name="failure">DECLINED ou UNAVAILABLE, tel que Payment l'envoie.</param>
    public SagaStep OnPaymentFailed(Guid paymentId, string failure, string reason, DateTimeOffset now)
    {
        if (State != SagaState.PaymentPending)
        {
            return SagaStep.Ignored(State, "PaymentFailed");
        }

        PaymentId = paymentId;
        return Fail(SagaState.Cancelled, SagaFailures.PaymentFailed, $"{failure} : {reason}", now, "PaymentFailed", new CancelOrder(Guid.NewGuid(), SagaFailures.PaymentFailed));
    }

    public SagaStep OnDeliveryCreated(Guid deliveryId, DateTimeOffset now, SagaTimeouts timeouts)
    {
        if (State != SagaState.DeliveryPending)
        {
            return SagaStep.Ignored(State, "DeliveryCreated");
        }

        DeliveryId = deliveryId;
        BeginWait(now, timeouts.DeliveryTimeout);
        return MoveTo(SagaState.InDelivery, "DeliveryCreated");
    }

    public SagaStep OnDeliveryFailed(string reason, DateTimeOffset now)
    {
        return State == SagaState.DeliveryPending
            ? Fail(SagaState.ManualIntervention, SagaFailures.DeliveryFailed, reason, now, "DeliveryFailed")
            : SagaStep.Ignored(State, "DeliveryFailed");
    }

    public SagaStep OnDeliveryCompleted(Guid deliveryId, DateTimeOffset now)
    {
        // DeliveryCompleted peut arriver avant DeliveryCreated (désordre) : la livraison est faite.
        var deliveryUnderway = State is SagaState.DeliveryPending or SagaState.InDelivery;
        if (!deliveryUnderway)
        {
            return SagaStep.Ignored(State, "DeliveryCompleted");
        }

        DeliveryId = deliveryId;
        EndSteps(now);
        return MoveTo(SagaState.Completed, "DeliveryCompleted", new CompleteOrder(Guid.NewGuid()));
    }

    /// <summary>
    /// À appeler quand <see cref="Deadline"/> est passé : nouvel essai de la commande en attente,
    /// ou échec de l'étape après le dernier essai.
    /// </summary>
    public SagaStep OnDeadline(DateTimeOffset now, SagaTimeouts timeouts)
    {
        var deadlinePassed = Deadline is { } deadline && now >= deadline;
        if (!deadlinePassed)
        {
            return SagaStep.Ignored(State, "DeadlineNotReached");
        }

        var attemptsLeft = Attempt < timeouts.MaxAttempts;
        return State switch
        {
            SagaState.PaymentPending when attemptsLeft => Retry(now, timeouts, NewInitiatePayment(PendingCommandId!.Value)),
            SagaState.PaymentPending => Fail(SagaState.Cancelled, SagaFailures.PaymentTimeout, detail: null, now, "Deadline", new CancelOrder(Guid.NewGuid(), SagaFailures.PaymentTimeout)),
            SagaState.DeliveryPending when attemptsLeft => Retry(now, timeouts, NewCreateDelivery(PendingCommandId!.Value)),
            SagaState.DeliveryPending => Fail(SagaState.ManualIntervention, SagaFailures.DeliveryTimeout, detail: null, now, "Deadline"),
            SagaState.InDelivery => Fail(SagaState.ManualIntervention, SagaFailures.DeliveryNotConfirmed, detail: null, now, "Deadline"),
            _ => SagaStep.Ignored(State, "Deadline"),
        };
    }

    private InitiatePayment NewInitiatePayment(Guid commandId) => new(commandId, Amount, Currency);

    private CreateDelivery NewCreateDelivery(Guid commandId) => new(commandId, CustomerId, RestaurantId, Delivery);

    /// <summary>Prépare une étape qui envoie une commande et attend sa réponse : premier essai.</summary>
    private SagaCommand BeginStep(DateTimeOffset now, TimeSpan timeout, Func<Guid, SagaCommand> command)
    {
        BeginWait(now, timeout);
        Attempt = 1;
        PendingCommandId = Guid.NewGuid();
        return command(PendingCommandId.Value);
    }

    /// <summary>Prépare une étape qui attend un fait, sans commande à renvoyer.</summary>
    private void BeginWait(DateTimeOffset now, TimeSpan timeout)
    {
        Attempt = 0;
        PendingCommandId = null;
        Deadline = now + timeout;
        UpdatedAt = now;
    }

    private SagaStep Retry(DateTimeOffset now, SagaTimeouts timeouts, SagaCommand resent)
    {
        Attempt++;
        Deadline = now + timeouts.StepTimeout;
        UpdatedAt = now;
        return SagaStep.Retried(State, $"Deadline, essai {Attempt}/{timeouts.MaxAttempts}", resent);
    }

    private SagaStep Fail(SagaState finalState, string failure, string? detail, DateTimeOffset now, string trigger, params SagaCommand[] commands)
    {
        FailureReason = failure;
        FailureDetail = detail;
        EndSteps(now);
        return MoveTo(finalState, $"{trigger} : {failure}", commands);
    }

    private void EndSteps(DateTimeOffset now)
    {
        Attempt = 0;
        PendingCommandId = null;
        Deadline = null;
        UpdatedAt = now;
    }

    /// <summary>Seul endroit qui change l'état : l'état de départ du <see cref="SagaStep"/> est donc toujours le bon.</summary>
    private SagaStep MoveTo(SagaState state, string reason, params SagaCommand[] commands)
    {
        var from = State;
        State = state;
        return SagaStep.Moved(from, state, reason, commands);
    }
}
