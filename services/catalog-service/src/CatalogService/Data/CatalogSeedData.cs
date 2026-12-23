using CatalogService.Domain;

namespace CatalogService.Data;

/// <summary>
/// Jeu de données de démonstration du catalogue.
/// Les identifiants sont fixes : Order Service, l'application web et les tests
/// peuvent s'y référer d'une exécution à l'autre.
/// Chaque appel renvoie de nouvelles instances, que le seed peut attacher au contexte.
/// </summary>
public static class CatalogSeedData
{
    public static readonly Guid LilleRestaurantId = new("0b6f1c2a-0001-4000-8000-000000000001");
    public static readonly Guid BruxellesRestaurantId = new("0b6f1c2a-0001-4000-8000-000000000002");

    public static readonly Guid ClassicBurgerId = new("0b6f1c2a-0002-4000-8000-000000000001");
    public static readonly Guid VeggieBurgerId = new("0b6f1c2a-0002-4000-8000-000000000002");
    public static readonly Guid CaesarSaladId = new("0b6f1c2a-0002-4000-8000-000000000003");
    public static readonly Guid FriesId = new("0b6f1c2a-0002-4000-8000-000000000004");
    public static readonly Guid LemonadeId = new("0b6f1c2a-0002-4000-8000-000000000005");
    public static readonly Guid ChocolateMousseId = new("0b6f1c2a-0002-4000-8000-000000000006");

    public static IReadOnlyList<Restaurant> Restaurants() =>
    [
        new() { Id = LilleRestaurantId, Name = "GoodFood Lille Centre", Address = "12 rue Faidherbe", City = "Lille" },
        new() { Id = BruxellesRestaurantId, Name = "GoodFood Bruxelles Louise", Address = "45 avenue Louise", City = "Bruxelles" },
    ];

    public static IReadOnlyList<Product> Products() =>
    [
        new() { Id = ClassicBurgerId, Name = "Burger classique", Description = "Bœuf, cheddar, salade, tomate", Category = "Burgers" },
        new() { Id = VeggieBurgerId, Name = "Burger végétarien", Description = "Galette de légumes, sauce yaourt", Category = "Burgers" },
        new() { Id = CaesarSaladId, Name = "Salade César", Description = "Poulet, parmesan, croûtons", Category = "Salades" },
        new() { Id = FriesId, Name = "Frites maison", Category = "Accompagnements" },
        new() { Id = LemonadeId, Name = "Limonade artisanale", Description = "33 cl", Category = "Boissons" },
        new() { Id = ChocolateMousseId, Name = "Mousse au chocolat", Category = "Desserts" },
    ];

    /// <summary>
    /// Cartes des deux restaurants. Les prix diffèrent d'un restaurant à l'autre,
    /// et chaque carte contient un produit indisponible pour démontrer le cas.
    /// </summary>
    public static IReadOnlyList<MenuItem> MenuItems() =>
    [
        Item("0b6f1c2a-0003-4000-8000-000000000001", LilleRestaurantId, ClassicBurgerId, 11.90m, isAvailable: true),
        Item("0b6f1c2a-0003-4000-8000-000000000002", LilleRestaurantId, VeggieBurgerId, 12.50m, isAvailable: true),
        Item("0b6f1c2a-0003-4000-8000-000000000003", LilleRestaurantId, CaesarSaladId, 10.90m, isAvailable: false),
        Item("0b6f1c2a-0003-4000-8000-000000000004", LilleRestaurantId, FriesId, 3.90m, isAvailable: true),
        Item("0b6f1c2a-0003-4000-8000-000000000005", LilleRestaurantId, LemonadeId, 3.50m, isAvailable: true),
        Item("0b6f1c2a-0003-4000-8000-000000000006", LilleRestaurantId, ChocolateMousseId, 4.90m, isAvailable: true),

        Item("0b6f1c2a-0003-4000-8000-000000000007", BruxellesRestaurantId, ClassicBurgerId, 12.90m, isAvailable: true),
        Item("0b6f1c2a-0003-4000-8000-000000000008", BruxellesRestaurantId, FriesId, 4.20m, isAvailable: true),
        Item("0b6f1c2a-0003-4000-8000-000000000009", BruxellesRestaurantId, LemonadeId, 3.80m, isAvailable: true),
        Item("0b6f1c2a-0003-4000-8000-000000000010", BruxellesRestaurantId, ChocolateMousseId, 5.20m, isAvailable: false),
    ];

    private static MenuItem Item(string id, Guid restaurantId, Guid productId, decimal price, bool isAvailable) =>
        new() { Id = new Guid(id), RestaurantId = restaurantId, ProductId = productId, Price = price, IsAvailable = isAvailable };
}
