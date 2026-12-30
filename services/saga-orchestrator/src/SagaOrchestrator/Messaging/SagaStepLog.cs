using SagaOrchestrator.Domain;

namespace SagaOrchestrator.Messaging;

/// <summary>
/// Journal des transitions de la Saga : une ligne par fait reçu ou délai dépassé, avec l'état
/// de départ, l'état d'arrivée, la raison et les commandes envoyées. Le niveau dit qui doit
/// regarder : <c>Error</c> pour une intervention manuelle (alerte OBS-1), <c>Warning</c> pour une
/// annulation ou un nouvel essai, <c>Information</c> pour le reste.
/// </summary>
public static class SagaStepLog
{
    public static void Write(ILogger logger, OrderSaga saga, SagaStep step)
    {
        var from = step.From is { } state ? SagaStateCodes.ToCode(state) : "(nouvelle)";
        var to = SagaStateCodes.ToCode(step.To);
        var commands = step.Commands.Count == 0 ? "aucune" : string.Join(", ", step.Commands.Select(c => RabbitMqTopology.Route(c).EventType));

        switch (step.Outcome)
        {
            case StepOutcome.Ignored:
                logger.LogInformation(
                    "Saga {OrderId} : {Reason} ignoré en {State}, rien ne change",
                    saga.OrderId, step.Reason, to);
                break;

            case StepOutcome.Retried:
                logger.LogWarning(
                    "Saga {OrderId} : pas de réponse en {State}, {Reason}, commande renvoyée : {Commands}",
                    saga.OrderId, to, step.Reason, commands);
                break;

            case StepOutcome.Moved when step.To == SagaState.ManualIntervention:
                logger.LogError(
                    "Saga {OrderId} : {From} -> {To} ({Reason}), intervention manuelle requise : {FailureReason} {FailureDetail}",
                    saga.OrderId, from, to, step.Reason, saga.FailureReason, saga.FailureDetail);
                break;

            case StepOutcome.Moved when step.To == SagaState.Cancelled:
                logger.LogWarning(
                    "Saga {OrderId} : {From} -> {To} ({Reason}), commandes : {Commands}, échec : {FailureReason} {FailureDetail}",
                    saga.OrderId, from, to, step.Reason, commands, saga.FailureReason, saga.FailureDetail);
                break;

            default:
                logger.LogInformation(
                    "Saga {OrderId} : {From} -> {To} ({Reason}), commandes : {Commands}",
                    saga.OrderId, from, to, step.Reason, commands);
                break;
        }
    }
}
