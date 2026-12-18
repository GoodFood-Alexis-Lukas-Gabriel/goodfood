namespace OrderService.Domain;

/// <summary>
/// Commande d'un client dans un restaurant. Elle ne se crée que par <see cref="Place"/>,
/// qui vérifie les règles et calcule le total : une commande enregistrée n'est jamais vide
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

    /// <summary>Restaurant de Catalog Service. Pas de clé étrangère : c'est une autre base.</summary>
    public Guid RestaurantId { get; private set; }

    public OrderStatus Status { get; private set; }

    /// <summary>Montant TTC en euros, calculé à la création à partir des lignes.</summary>
    public decimal TotalAmount { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public IReadOnlyList<OrderItem> Items => _items;

    /// <summary>Clé d'idempotence envoyée par le client à la création, s'il en a envoyé une.</summary>
    public string? IdempotencyKey { get; private set; }

    /// <summary>Empreinte de la demande associée à <see cref="IdempotencyKey"/>.</summary>
    public string? RequestFingerprint { get; private set; }

    /// <summary>
    /// Crée une commande en attente de paiement. Le total est calculé ici, jamais repris
    /// du client. Si le client envoie le total qu'il a vu (<paramref name="expectedTotal"/>),
    /// un écart refuse la commande : le client ne paie pas un montant qu'il n'a pas vu.
    /// </summary>
    /// <exception cref="OrderRuleException">Une règle n'est pas respectée ; rien n'est créé.</exception>
    public static Order Place(
        string customerId,
        Guid restaurantId,
        IReadOnlyCollection<OrderLine> lines,
        DateTimeOffset now,
        decimal? expectedTotal = null,
        OrderIdempotency? idempotency = null)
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

        if (idempotency is not null
            && (string.IsNullOrWhiteSpace(idempotency.Key) || idempotency.Key.Length > OrderIdempotency.MaxKeyLength
                || idempotency.RequestFingerprint.Length != OrderIdempotency.FingerprintLength))
        {
            throw new OrderRuleException(
                OrderRuleViolation.InvalidIdempotencyKey,
                $"La clé d'idempotence fait de 1 à {OrderIdempotency.MaxKeyLength} caractères.");
        }

        if (lines.Select(l => l.MenuItemId).Distinct().Count() != lines.Count)
        {
            throw new OrderRuleException(OrderRuleViolation.DuplicateMenuItem, "Un même article apparaît sur deux lignes : regrouper les quantités.");
        }

        var order = new Order
        {
            Id = Guid.CreateVersion7(now),
            CustomerId = customerId,
            RestaurantId = restaurantId,
            Status = OrderStatus.PendingPayment,
            // PostgreSQL (timestamptz) n'accepte que des dates UTC.
            CreatedAt = now.ToUniversalTime(),
            IdempotencyKey = idempotency?.Key,
            RequestFingerprint = idempotency?.RequestFingerprint,
        };
        order._items.AddRange(lines.Select(line => new OrderItem(order.Id, line)));
        order.TotalAmount = order.ComputeTotal();

        if (expectedTotal is { } expected && expected != order.TotalAmount)
        {
            throw new OrderRuleException(
                OrderRuleViolation.TotalMismatch,
                $"Le total affiché ({expected}) ne correspond pas au total calculé ({order.TotalAmount}).");
        }

        return order;
    }

    /// <summary>
    /// Annule la commande (demande CancelOrder de la Saga). Une commande déjà annulée reste
    /// annulée : renvoie faux, sans erreur.
    /// </summary>
    /// <exception cref="OrderTransitionException">La commande est déjà livrée.</exception>
    public bool Cancel()
    {
        if (Status == OrderStatus.Cancelled)
        {
            return false;
        }

        if (Status == OrderStatus.Delivered)
        {
            throw new OrderTransitionException(Id, Status, OrderStatus.Cancelled);
        }

        Status = OrderStatus.Cancelled;
        return true;
    }

    /// <summary>
    /// Clôture la commande livrée (demande CompleteOrder de la Saga). Une commande déjà livrée
    /// le reste : renvoie faux, sans erreur.
    /// </summary>
    /// <exception cref="OrderTransitionException">La commande est annulée.</exception>
    public bool Complete()
    {
        if (Status == OrderStatus.Delivered)
        {
            return false;
        }

        if (Status == OrderStatus.Cancelled)
        {
            throw new OrderTransitionException(Id, Status, OrderStatus.Delivered);
        }

        Status = OrderStatus.Delivered;
        return true;
    }

    /// <summary>Somme des lignes : prix unitaire × quantité.</summary>
    public decimal ComputeTotal() => _items.Sum(item => item.LineTotal);

    /// <summary>Vrai si le total enregistré est bien la somme des lignes (vérification après relecture).</summary>
    public bool HasConsistentTotal() => _items.Count > 0 && TotalAmount == ComputeTotal();

    private static void CheckLine(OrderLine line)
    {
        if (line.MenuItemId == Guid.Empty)
        {
            throw new OrderRuleException(OrderRuleViolation.MissingMenuItem, "Article de la carte absent.");
        }

        if (string.IsNullOrWhiteSpace(line.ProductName) || line.ProductName.Trim().Length > OrderLimits.MaxProductNameLength)
        {
            throw new OrderRuleException(OrderRuleViolation.MissingProductName, $"Libellé absent ou de plus de {OrderLimits.MaxProductNameLength} caractères.");
        }

        if (line.Quantity is < 1 or > OrderLimits.MaxQuantity)
        {
            throw new OrderRuleException(OrderRuleViolation.InvalidQuantity, $"La quantité va de 1 à {OrderLimits.MaxQuantity}.");
        }

        // Un prix en centimes : 11.9 et 11.90 sont acceptés, 11.905 non (la base l'arrondirait sans le dire).
        if (line.UnitPrice <= 0 || line.UnitPrice > OrderLimits.MaxUnitPrice
            || line.UnitPrice != Math.Round(line.UnitPrice, OrderLimits.PriceScale))
        {
            throw new OrderRuleException(OrderRuleViolation.InvalidUnitPrice, "Le prix unitaire est positif, en euros et centimes.");
        }
    }
}
