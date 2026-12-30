namespace OrderService.Domain;

/// <summary>
/// Statut global d'une commande, vu par le client. Les changements de statut sont
/// décidés par la Saga (GF-41) et appliqués par Order Service (GF-39), ou suivis par Order à partir
/// des événements de Payment et de Delivery (D-25).
/// L'ordre des valeurs est celui du parcours : <see cref="Order.AdvanceTo"/> s'en sert pour ne
/// jamais faire reculer une commande. La base stocke les codes, pas ces nombres.
/// </summary>
public enum OrderStatus
{
    /// <summary>Commande créée, paiement en attente.</summary>
    PendingPayment,

    /// <summary>Paiement autorisé.</summary>
    Paid,

    /// <summary>Livraison demandée, pas encore prise en charge par un livreur.</summary>
    DeliveryPending,

    /// <summary>Un livreur transporte la commande.</summary>
    InDelivery,

    /// <summary>Commande remise au client.</summary>
    Delivered,

    /// <summary>Commande annulée (paiement refusé, compensation de la Saga).</summary>
    Cancelled,
}

/// <summary>
/// Codes des statuts tels qu'ils sont écrits en base, et plus tard dans l'API et les
/// messages : <c>PENDING_PAYMENT</c>, <c>PAID</c>… C'est le seul endroit qui les définit.
/// </summary>
public static class OrderStatusCodes
{
    private static readonly IReadOnlyDictionary<OrderStatus, string> Codes = new Dictionary<OrderStatus, string>
    {
        [OrderStatus.PendingPayment] = "PENDING_PAYMENT",
        [OrderStatus.Paid] = "PAID",
        [OrderStatus.DeliveryPending] = "DELIVERY_PENDING",
        [OrderStatus.InDelivery] = "IN_DELIVERY",
        [OrderStatus.Delivered] = "DELIVERED",
        [OrderStatus.Cancelled] = "CANCELLED",
    };

    private static readonly IReadOnlyDictionary<string, OrderStatus> Statuses =
        Codes.ToDictionary(pair => pair.Value, pair => pair.Key);

    /// <summary>Longueur du plus long code, pour dimensionner la colonne.</summary>
    public static int MaxLength { get; } = Codes.Values.Max(code => code.Length);

    public static IEnumerable<string> All => Codes.Values;

    public static string ToCode(OrderStatus status) => Codes[status];

    public static OrderStatus Parse(string code) =>
        Statuses.TryGetValue(code, out var status)
            ? status
            : throw new ArgumentOutOfRangeException(nameof(code), code, "Statut de commande inconnu.");
}
