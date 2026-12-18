namespace OrderService.Domain;

/// <summary>
/// Commande d'un client dans un restaurant. Elle ne se crÃ©e que par <see cref="Place"/>,
/// qui vÃ©rifie les rÃ¨gles et calcule le total : une commande enregistrÃ©e n'est jamais vide
/// et son total est toujours la somme de ses lignes.
/// </summary>
public class Order
{
    private readonly List<OrderItem> _items = [];

    // Pour EF Core, qui relit la commande depuis la base.
    private Order()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>Identifiant Keycloak du client (claim <c>sub</c> du JWT, GF-38).</summary>
    public string CustomerId { get; private set; } = "";

    /// <summary>Restaurant de Catalog Service. Pas de clÃ© Ã©trangÃ¨re : c'est une autre base.</summary>
    public Guid RestaurantId { get; private set; }

    public OrderStatus Status { get; private set; }

    /// <summary>Montant TTC en euros, calculÃ© Ã  la crÃ©ation Ã  partir des lignes.</summary>
    public decimal TotalAmount { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public IReadOnlyList<OrderItem> Items => _items;

    /// <summary>
    /// CrÃ©e une commande en attente de paiement. Le total est calculÃ© ici, jamais repris
    /// du client. Si le client envoie le total qu'il a vu (<paramref name="expectedTotal"/>),
    /// un Ã©cart refuse la commande : le client ne paie pas un montant qu'il n'a pas vu.
    /// </summary>
    /// <exception cref="OrderRuleException">Une rÃ¨gle n'est pas respectÃ©e ; rien n'est crÃ©Ã©.</exception>
    public static Order Place(
        string customerId,
        Guid restaurantId,
        IReadOnlyCollection<OrderLine> lines,
        DateTimeOffset now,
        decimal? expectedTotal = null)
    {
        if (string.IsNullOrWhiteSpace(customerId) || customerId.Length > OrderLimits.MaxCustomerIdLength)
        {
            throw new OrderRuleException(OrderRuleViolation.MissingCustomer, "Client absent ou identifiant trop long.");
        }

        if (restaurantId == Guid.Empty)
        {
            throw new OrderRuleException(OrderRuleViolation.MissingRestaurant, "Restaurant absent.");
        }

        if (lines.Count == 0)
        {
            throw new OrderRuleException(OrderRuleViolation.EmptyOrder, "Une commande contient au moins un article.");
        }

        if (lines.Count > OrderLimits.MaxLines)
        {
            throw new OrderRuleException(OrderRuleViolation.TooManyLines, $"Au plus {OrderLimits.MaxLines} lignes par commande.");
        }

        foreach (var line in lines)
        {
            CheckLine(line);
        }

        if (lines.Select(l => l.MenuItemId).Distinct().Count() != lines.Count)
        {
            throw new OrderRuleException(OrderRuleViolation.DuplicateMenuItem, "Un mÃªme article apparaÃ®t sur deux lignes : regrouper les quantitÃ©s.");
        }

        var order = new Order
        {
            Id = Guid.CreateVersion7(now),
            CustomerId = customerId,
            RestaurantId = restaurantId,
            Status = OrderStatus.PendingPayment,
            // PostgreSQL (timestamptz) n'accepte que des dates UTC.
            CreatedAt = now.ToUniversalTime(),
        };
        order._items.AddRange(lines.Select(line => new OrderItem(order.Id, line)));
        order.TotalAmount = order.ComputeTotal();

        if (expectedTotal is { } expected && expected != order.TotalAmount)
        {
            throw new OrderRuleException(
                OrderRuleViolation.TotalMismatch,
                $"Le total affichÃ© ({expected}) ne correspond pas au total calculÃ© ({order.TotalAmount}).");
        }

        return order;
    }

    /// <summary>Somme des lignes : prix unitaire Ã— quantitÃ©.</summary>
    public decimal ComputeTotal() => _items.Sum(item => item.LineTotal);

    /// <summary>Vrai si le total enregistrÃ© est bien la somme des lignes (vÃ©rification aprÃ¨s relecture).</summary>
    public bool HasConsistentTotal() => _items.Count > 0 && TotalAmount == ComputeTotal();

    private static void CheckLine(OrderLine line)
    {
        if (line.MenuItemId == Guid.Empty)
        {
            throw new OrderRuleException(OrderRuleViolation.MissingMenuItem, "Article de la carte absent.");
        }

        if (string.IsNullOrWhiteSpace(line.ProductName) || line.ProductName.Trim().Length > OrderLimits.MaxProductNameLength)
        {
            throw new OrderRuleException(OrderRuleViolation.MissingProductName, $"LibellÃ© absent ou de plus de {OrderLimits.MaxProductNameLength} caractÃ¨res.");
        }

        if (line.Quantity is < 1 or > OrderLimits.MaxQuantity)
        {
            throw new OrderRuleException(OrderRuleViolation.InvalidQuantity, $"La quantitÃ© va de 1 Ã  {OrderLimits.MaxQuantity}.");
        }

        // Un prix en centimes : 11.9 et 11.90 sont acceptÃ©s, 11.905 non (la base l'arrondirait sans le dire).
        if (line.UnitPrice <= 0 || line.UnitPrice > OrderLimits.MaxUnitPrice
            || line.UnitPrice != Math.Round(line.UnitPrice, OrderLimits.PriceScale))
        {
            throw new OrderRuleException(OrderRuleViolation.InvalidUnitPrice, "Le prix unitaire est positif, en euros et centimes.");
        }
    }
}
