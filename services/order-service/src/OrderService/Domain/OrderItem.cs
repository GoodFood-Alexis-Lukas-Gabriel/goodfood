namespace OrderService.Domain;

/// <summary>
/// Ligne d'une commande. Le libellé et le prix unitaire sont copiés du catalogue au moment
/// de la commande et ne changent plus : si le restaurant modifie sa carte ensuite, la
/// commande garde ce que le client a vu et payé. Aucune propriété n'a de setter public.
/// </summary>
public class OrderItem
{
    // Pour EF Core, qui relit la ligne depuis la base.
    private OrderItem()
    {
    }

    internal OrderItem(Guid orderId, OrderLine line)
    {
        Id = Guid.CreateVersion7();
        OrderId = orderId;
        MenuItemId = line.MenuItemId;
        ProductName = line.ProductName.Trim();
        UnitPrice = line.UnitPrice;
        Quantity = line.Quantity;
    }

    public Guid Id { get; private set; }

    public Guid OrderId { get; private set; }

    /// <summary>Ligne de carte de Catalog Service (produit dans un restaurant). Pas de clé étrangère : c'est une autre base.</summary>
    public Guid MenuItemId { get; private set; }

    /// <summary>Libellé du produit au moment de la commande.</summary>
    public string ProductName { get; private set; } = "";

    /// <summary>Prix unitaire TTC en euros au moment de la commande.</summary>
    public decimal UnitPrice { get; private set; }

    public int Quantity { get; private set; }

    /// <summary>Prix unitaire × quantité, calculé, jamais stocké.</summary>
    public decimal LineTotal => UnitPrice * Quantity;
}
