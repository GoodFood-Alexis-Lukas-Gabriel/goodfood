namespace OrderService.Domain;

/// <summary>
/// Ligne demandée par le client, avant création de la commande : l'article de la carte,
/// son libellé et son prix tels que le catalogue les donne, et la quantité.
/// </summary>
public record OrderLine(Guid MenuItemId, string ProductName, decimal UnitPrice, int Quantity);

/// <summary>
/// Clé d'idempotence d'une création de commande : le même client qui renvoie la même clé
/// retrouve la même commande. L'empreinte résume la demande, pour repérer une clé réutilisée
/// avec un autre panier.
/// </summary>
public record OrderIdempotency(string Key, string RequestFingerprint)
{
    /// <summary>Assez pour un UUID ou un identifiant généré par le client.</summary>
    public const int MaxKeyLength = 100;

    /// <summary>SHA-256 en hexadécimal.</summary>
    public const int FingerprintLength = 64;
}

/// <summary>Raison pour laquelle une commande est refusée.</summary>
public enum OrderRuleViolation
{
    MissingCustomer,
    MissingRestaurant,
    UnknownRestaurant,
    UnknownMenuItem,
    UnavailableMenuItem,
    EmptyOrder,
    TooManyLines,
    MissingMenuItem,
    DuplicateMenuItem,
    MissingProductName,
    InvalidQuantity,
    InvalidUnitPrice,
    TotalMismatch,
    InvalidIdempotencyKey,
    MissingDeliveryAddress,
    InvalidDeliveryAddress,
    InvalidPickupAddress,
}

/// <summary>Une règle de la commande n'est pas respectée : rien n'est créé.</summary>
public class OrderRuleException(OrderRuleViolation violation, string message) : Exception(message)
{
    public OrderRuleViolation Violation { get; } = violation;
}

/// <summary>Changement de statut impossible : la demande ne peut pas être appliquée.</summary>
public class OrderTransitionException(Guid orderId, OrderStatus from, OrderStatus to)
    : Exception($"La commande {orderId} est {OrderStatusCodes.ToCode(from)} : elle ne peut pas passer en {OrderStatusCodes.ToCode(to)}.");

/// <summary>Limites d'une commande. Les tailles de colonnes du DbContext s'appuient sur elles.</summary>
public static class OrderLimits
{
    /// <summary>Identifiant Keycloak du client (claim <c>sub</c>, un UUID de 36 caractères), avec de la marge.</summary>
    public const int MaxCustomerIdLength = 64;

    /// <summary>Même longueur que le nom d'un produit dans Catalog Service.</summary>
    public const int MaxProductNameLength = 120;

    /// <summary>Même longueur que le nom d'un restaurant dans Catalog Service.</summary>
    public const int MaxRestaurantNameLength = 120;

    // Tailles d'une adresse : les mêmes que le contrat apis/events/address.v1.schema.json.
    public const int MaxStreetLength = 200;
    public const int MinPostalCodeLength = 4;
    public const int MaxPostalCodeLength = 10;
    public const int MaxCityLength = 100;
    public const int CountryCodeLength = 2;
    public const int MaxInstructionsLength = 200;

    /// <summary>Un panier de restaurant, pas une commande de gros. Borne aussi le montant total.</summary>
    public const int MaxQuantity = 20;

    public const int MaxLines = 50;

    /// <summary>Prix en euros, centimes compris : deux décimales.</summary>
    public const int PriceScale = 2;

    /// <summary>Chiffres d'un prix unitaire (numeric(10,2), comme le catalogue).</summary>
    public const int UnitPricePrecision = 10;

    /// <summary>Chiffres du total : assez pour MaxLines lignes × MaxQuantity × le plus grand prix unitaire.</summary>
    public const int TotalPrecision = 14;

    /// <summary>Le plus grand prix unitaire que la colonne peut contenir (99 999 999,99).</summary>
    public static readonly decimal MaxUnitPrice =
        (decimal)Math.Pow(10, UnitPricePrecision - PriceScale) - 1m / (decimal)Math.Pow(10, PriceScale);
}
