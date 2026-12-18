using OrderService.Domain;

namespace OrderService.Api;

/// <summary>
/// Panier envoyé par l'application web. Le libellé et le prix ne sont pas envoyés : Order
/// les lit dans Catalog. <c>ExpectedTotal</c> est le total affiché au client ; s'il est
/// envoyé et diffère du total calculé, la commande est refusée.
/// </summary>
public record PlaceOrderRequest(Guid RestaurantId, List<PlaceOrderItem>? Items, decimal? ExpectedTotal = null);

/// <summary>Un article de la carte (identifiant de ligne de carte de Catalog) et sa quantité.</summary>
public record PlaceOrderItem(Guid MenuItemId, int Quantity);

/// <summary>
/// Commande telle que l'API la renvoie. <c>Status</c> vaut PENDING_PAYMENT, PAID,
/// DELIVERY_PENDING, IN_DELIVERY, DELIVERED ou CANCELLED. Montants TTC en euros.
/// </summary>
public record OrderResponse(
    Guid Id,
    string CustomerId,
    Guid RestaurantId,
    string Status,
    decimal TotalAmount,
    DateTimeOffset CreatedAt,
    List<OrderItemResponse> Items)
{
    public static OrderResponse From(Order order) => new(
        order.Id,
        order.CustomerId,
        order.RestaurantId,
        OrderStatusCodes.ToCode(order.Status),
        order.TotalAmount,
        order.CreatedAt,
        order.Items
            .OrderBy(i => i.ProductName, StringComparer.Ordinal).ThenBy(i => i.MenuItemId)
            .Select(i => new OrderItemResponse(i.MenuItemId, i.ProductName, i.UnitPrice, i.Quantity, i.LineTotal))
            .ToList());
}

/// <summary>Ligne de commande : libellé et prix unitaire figés au moment de la commande.</summary>
public record OrderItemResponse(Guid MenuItemId, string ProductName, decimal UnitPrice, int Quantity, decimal LineTotal);
