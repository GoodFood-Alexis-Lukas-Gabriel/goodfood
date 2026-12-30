namespace SagaOrchestrator.Domain;

/// <summary>
/// Étape où en est la Saga d'une commande. Diagramme et transitions :
/// docs/saga-state-machine.md.
/// </summary>
public enum SagaState
{
    /// <summary>InitiatePayment envoyé, la Saga attend la réponse de Payment.</summary>
    PaymentPending,

    /// <summary>Paiement prélevé, CreateDelivery envoyé, la Saga attend que Delivery crée la mission.</summary>
    DeliveryPending,

    /// <summary>Mission créée : la Saga attend que le livreur confirme la remise.</summary>
    InDelivery,

    /// <summary>Commande livrée : CompleteOrder envoyé. Fin.</summary>
    Completed,

    /// <summary>Paiement refusé ou sans réponse : CancelOrder envoyé. Rien n'a été prélevé.</summary>
    Cancelled,

    /// <summary>
    /// Client débité sans livraison possible, ou livraison jamais confirmée : une personne doit
    /// regarder la commande (remboursement à la main, décision D-23). Fin, pour la Saga.
    /// </summary>
    ManualIntervention,
}

/// <summary>
/// Codes des états écrits en base et dans les logs : <c>PAYMENT_PENDING</c>… C'est le seul
/// endroit qui les définit : la contrainte de la base est générée à partir d'eux.
/// </summary>
public static class SagaStateCodes
{
    private static readonly IReadOnlyDictionary<SagaState, string> Codes = new Dictionary<SagaState, string>
    {
        [SagaState.PaymentPending] = "PAYMENT_PENDING",
        [SagaState.DeliveryPending] = "DELIVERY_PENDING",
        [SagaState.InDelivery] = "IN_DELIVERY",
        [SagaState.Completed] = "COMPLETED",
        [SagaState.Cancelled] = "CANCELLED",
        [SagaState.ManualIntervention] = "MANUAL_INTERVENTION",
    };

    private static readonly IReadOnlyDictionary<string, SagaState> States =
        Codes.ToDictionary(pair => pair.Value, pair => pair.Key);

    /// <summary>Longueur du plus long code, pour dimensionner la colonne.</summary>
    public static int MaxLength { get; } = Codes.Values.Max(code => code.Length);

    public static IEnumerable<string> All => Codes.Values;

    public static string ToCode(SagaState state) => Codes[state];

    public static SagaState Parse(string code) =>
        States.TryGetValue(code, out var state)
            ? state
            : throw new ArgumentOutOfRangeException(nameof(code), code, "État de Saga inconnu.");
}
