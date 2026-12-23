namespace CatalogService.Api;

/// <summary>Restaurant tel que l'API le renvoie.</summary>
public record RestaurantResponse(Guid Id, string Name, string Address, string City);

/// <summary>
/// Ligne de la carte d'un restaurant. <c>Id</c> identifie la ligne de carte, <c>ProductId</c> le produit ;
/// le prix (TTC, en euros) et la disponibilité sont ceux de ce restaurant.
/// </summary>
public record MenuItemResponse(
    Guid Id,
    Guid ProductId,
    string Name,
    string? Description,
    string Category,
    decimal Price,
    bool IsAvailable);
