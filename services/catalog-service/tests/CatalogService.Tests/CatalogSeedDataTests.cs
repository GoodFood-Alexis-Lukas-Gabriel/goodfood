using CatalogService.Data;

namespace CatalogService.Tests;

/// <summary>
/// Vérifie que le jeu de démonstration respecte les critères de GF-34 et
/// permet de construire une commande (produit disponible, prix valide).
/// </summary>
public class CatalogSeedDataTests
{
    [Fact]
    public void Demo_catalog_has_at_least_one_restaurant_and_several_products()
    {
        Assert.NotEmpty(CatalogSeedData.Restaurants());
        Assert.True(CatalogSeedData.Products().Count >= 2);
    }

    [Fact]
    public void Every_menu_item_has_a_positive_price()
    {
        Assert.All(CatalogSeedData.MenuItems(), m => Assert.True(m.Price > 0, $"{m.Id} : prix {m.Price}"));
    }

    [Fact]
    public void Every_restaurant_offers_available_and_unavailable_items()
    {
        foreach (var restaurant in CatalogSeedData.Restaurants())
        {
            var menu = CatalogSeedData.MenuItems().Where(m => m.RestaurantId == restaurant.Id).ToList();
            Assert.Contains(menu, m => m.IsAvailable);
            Assert.Contains(menu, m => !m.IsAvailable);
        }
    }

    [Fact]
    public void Menu_items_reference_existing_restaurants_and_products()
    {
        var restaurantIds = CatalogSeedData.Restaurants().Select(r => r.Id).ToHashSet();
        var productIds = CatalogSeedData.Products().Select(p => p.Id).ToHashSet();

        Assert.All(CatalogSeedData.MenuItems(), m =>
        {
            Assert.Contains(m.RestaurantId, restaurantIds);
            Assert.Contains(m.ProductId, productIds);
        });
    }

    [Fact]
    public void Identifiers_are_unique_and_a_product_appears_once_per_restaurant()
    {
        AssertUnique(CatalogSeedData.Restaurants().Select(r => r.Id));
        AssertUnique(CatalogSeedData.Products().Select(p => p.Id));
        AssertUnique(CatalogSeedData.MenuItems().Select(m => m.Id));
        AssertUnique(CatalogSeedData.MenuItems().Select(m => (m.RestaurantId, m.ProductId)));
    }

    [Fact]
    public void Seed_data_is_identical_from_one_call_to_the_next()
    {
        var first = CatalogSeedData.MenuItems().Select(m => (m.Id, m.RestaurantId, m.ProductId, m.Price, m.IsAvailable));
        var second = CatalogSeedData.MenuItems().Select(m => (m.Id, m.RestaurantId, m.ProductId, m.Price, m.IsAvailable));

        Assert.Equal(first, second);
    }

    private static void AssertUnique<T>(IEnumerable<T> values)
    {
        var list = values.ToList();
        Assert.Equal(list.Count, list.Distinct().Count());
    }
}
