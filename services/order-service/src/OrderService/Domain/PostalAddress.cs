namespace OrderService.Domain;

/// <summary>
/// Adresse postale figée dans la commande (contrat : apis/events/address.v1.schema.json).
/// Le code postal et le pays manquent pour l'adresse d'un restaurant : Catalog ne les connaît pas.
/// </summary>
public record PostalAddress(string Street, string? PostalCode, string City, string? Country, string? Instructions = null)
{
    /// <summary>Pays de la franchise (France, Belgique, Luxembourg), codes ISO 3166-1 alpha-2.</summary>
    public static readonly IReadOnlySet<string> FranchiseCountries = new HashSet<string>(StringComparer.Ordinal) { "FR", "BE", "LU" };
}

/// <summary>
/// Où le repas est retiré et où il est livré, figé au moment de la commande comme le prix
/// des articles : un changement d'adresse du restaurant dans Catalog ne change pas une
/// commande déjà passée.
/// </summary>
public record OrderDelivery(string RestaurantName, PostalAddress PickupAddress, PostalAddress? DeliveryAddress);
