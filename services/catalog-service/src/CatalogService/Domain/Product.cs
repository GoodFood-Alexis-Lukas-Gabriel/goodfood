namespace CatalogService.Domain;

/// <summary>
/// Produit de référence de la franchise, commun à tous les restaurants.
/// Il ne porte ni prix ni disponibilité : ces informations dépendent du
/// restaurant et sont portées par <see cref="MenuItem"/>.
/// </summary>
public class Product
{
    public Guid Id { get; set; }

    public required string Name { get; set; }

    public string? Description { get; set; }

    /// <summary>Rubrique d'affichage de la carte (par exemple « Burgers », « Boissons »).</summary>
    public required string Category { get; set; }
}
