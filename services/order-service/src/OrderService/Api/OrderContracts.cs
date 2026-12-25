using OrderService.Domain;

namespace OrderService.Api;

/// <summary>
/// Panier envoyé par l'application web. Le libellé et le prix ne sont pas envoyés : Order
/// les lit dans Catalog. <c>ExpectedTotal</c> est le total affiché au client ; s'il est
/// envoyé et diffère du total calculé, la commande est refusée. <c>DeliveryAddress</c> est
/// obligatoire ; l'adresse du restaurant, elle, vient de Catalog.
/// </summary>
public record PlaceOrderRequest(
    Guid RestaurantId,
    List<PlaceOrderItem>? Items,
    decimal? ExpectedTotal = null,
    AddressDto? DeliveryAddress = null);

/// <summary>
/// Adresse postale. Pour une livraison : voie, code postal, ville et pays (FR, BE ou LU)
/// obligatoires, indications facultatives. L'adresse d'un restaurant n'a ni code postal ni pays.
/// </summary>
public record AddressDto(string? Street, string? PostalCode, string? City, string? Country, string? Instructions = null)
{
    public PostalAddress ToDomain() => new(Street ?? "", PostalCode, City ?? "", Country, Instructions);

    public static AddressDto From(PostalAddress address) =>
        new(address.Street, address.PostalCode, address.City, address.Country, address.Instructions);
}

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
    string RestaurantName,
    AddressDto PickupAddress,
    AddressDto DeliveryAddress,
    string Status,
    decimal TotalAmount,
    DateTimeOffset CreatedAt,
    List<OrderItemResponse> Items)
{
    public static OrderResponse From(Order order) => new(
        order.Id,
        order.CustomerId,
        order.RestaurantId,
        order.RestaurantName,
        AddressDto.From(order.PickupAddress),
        AddressDto.From(order.DeliveryAddress),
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
