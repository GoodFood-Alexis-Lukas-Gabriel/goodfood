namespace CatalogService.Domain;

/// <summary>
/// Restaurant de la franchise qui propose une carte.
/// Le POC ne gère que les données utiles au catalogue : la gestion complète
/// des restaurants (Restaurant Service) est hors POC.
/// </summary>
public class Restaurant
{
    public Guid Id { get; set; }

    public required string Name { get; set; }

    public required string Address { get; set; }

    public required string City { get; set; }

    /// <summary>Carte du restaurant : les produits qu'il propose, avec son prix et sa disponibilité.</summary>
    public List<MenuItem> MenuItems { get; set; } = [];
}
