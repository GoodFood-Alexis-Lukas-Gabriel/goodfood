using System.ComponentModel.DataAnnotations;

namespace SagaOrchestrator.Domain;

/// <summary>
/// Délais des étapes (risque APP-14 : aucune commande ne reste dans un état intermédiaire
/// au-delà de son délai). Section « Saga » de la configuration, par exemple Saga__StepTimeout=00:00:30.
/// Valeurs par défaut décidées le 23/12/2026 pour le POC.
/// </summary>
public sealed class SagaTimeouts
{
    public const string SectionName = "Saga";

    /// <summary>Attente d'une réponse de Payment, ou de la création de la mission par Delivery, pour un essai.</summary>
    [Range(typeof(TimeSpan), "00:00:01", "01:00:00")]
    public TimeSpan StepTimeout { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Nombre d'envois d'une même commande, le premier compris, avant l'échec de l'étape.</summary>
    [Range(1, 10)]
    public int MaxAttempts { get; init; } = 3;

    /// <summary>Attente de la confirmation de la livraison, une fois la mission créée (livreur humain).</summary>
    [Range(typeof(TimeSpan), "00:00:01", "1.00:00:00")]
    public TimeSpan DeliveryTimeout { get; init; } = TimeSpan.FromHours(2);

    /// <summary>
    /// Intervalle entre deux relevés des délais dépassés. Un délai est donc traité au plus tard
    /// cet intervalle après son échéance.
    /// </summary>
    [Range(typeof(TimeSpan), "00:00:00.050", "00:01:00")]
    public TimeSpan DeadlineCheckInterval { get; init; } = TimeSpan.FromSeconds(5);
}
