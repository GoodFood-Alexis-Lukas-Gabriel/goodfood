namespace OrderService.Messaging;

/// <summary>
/// Identifiant de corrélation d'un parcours : repris de l'en-tête X-Correlation-Id posé par la
/// gateway (GF-28), ou créé ici s'il manque ou n'est pas utilisable.
/// </summary>
public static class CorrelationIds
{
    /// <summary>Même borne que l'enveloppe des messages (apis/events/envelope.v1.schema.json).</summary>
    public const int MaxLength = 100;

    public static string OrNew(string? received) =>
        string.IsNullOrWhiteSpace(received) || received.Length > MaxLength || received.Any(char.IsControl)
            ? Guid.NewGuid().ToString()
            : received;
}
