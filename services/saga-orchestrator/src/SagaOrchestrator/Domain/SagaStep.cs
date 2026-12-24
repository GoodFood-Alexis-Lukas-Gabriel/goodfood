namespace SagaOrchestrator.Domain;

/// <summary>Ce qu'un événement ou un délai dépassé a fait à la Saga.</summary>
public enum StepOutcome
{
    /// <summary>La Saga a changé d'état.</summary>
    Moved,

    /// <summary>Délai dépassé, essai suivant : même état, même commande renvoyée.</summary>
    Retried,

    /// <summary>
    /// Rien n'a changé : l'événement ne correspond plus à l'état (doublon, retard, désordre),
    /// ou le délai n'est pas encore passé (APP-15). À tracer, sans erreur.
    /// </summary>
    Ignored,
}

/// <summary>
/// Résultat d'une étape : les commandes à envoyer, et de quoi journaliser la transition
/// (état de départ, d'arrivée, raison). <see cref="From"/> est absent quand la Saga vient de naître.
/// </summary>
public sealed record SagaStep(StepOutcome Outcome, SagaState? From, SagaState To, string Reason, IReadOnlyList<SagaCommand> Commands)
{
    public static SagaStep Moved(SagaState? from, SagaState to, string reason, params SagaCommand[] commands) =>
        new(StepOutcome.Moved, from, to, reason, commands);

    public static SagaStep Retried(SagaState state, string reason, SagaCommand resent) =>
        new(StepOutcome.Retried, state, state, reason, [resent]);

    public static SagaStep Ignored(SagaState state, string reason) =>
        new(StepOutcome.Ignored, state, state, reason, []);
}
