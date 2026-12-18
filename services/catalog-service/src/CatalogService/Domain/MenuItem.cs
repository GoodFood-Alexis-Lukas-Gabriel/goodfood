namespace CatalogService.Domain;

/// <summary>
/// Ligne de la carte d'un restaurant : un produit, son prix et sa disponibilité
/// dans ce restaurant. C'est la version simplifiée de l'assortiment local
/// (Local Assortment Service, hors POC).
/// </summary>
public class MenuItem
{
    public Guid Id { get; set; }

    public Guid RestaurantId { get; set; }

    public Restaurant? Restaurant { get; set; }

    public Guid ProductId { get; set; }

    public Product? Product { get; set; }

    /// <summary>Prix TTC en euros (France, Belgique et Luxembourg utilisent tous l'euro).</summary>
    public decimal Price { get; set; }

    /// <summary>Faux quand le restaurant ne peut pas servir le produit (rupture, retrait temporaire).</summary>
    public bool IsAvailable { get; set; }
}
