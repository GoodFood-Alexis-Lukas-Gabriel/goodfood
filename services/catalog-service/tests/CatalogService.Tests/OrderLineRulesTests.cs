using CatalogService.Domain;

namespace CatalogService.Tests;

/// <summary>Règles de disponibilité et de prix d'une ligne de commande (risque APP-2).</summary>
public class OrderLineRulesTests
{
    private static readonly Guid Restaurant = Guid.NewGuid();

    private static MenuItem Item(decimal price = 11.90m, bool isAvailable = true, Guid? restaurantId = null) =>
        new() { Id = Guid.NewGuid(), RestaurantId = restaurantId ?? Restaurant, ProductId = Guid.NewGuid(), Price = price, IsAvailable = isAvailable };

    [Fact]
    public void Available_item_at_catalog_price_is_accepted()
    {
        var item = Item();

        Assert.Null(OrderLineRules.Check(Restaurant, new(item.Id, 11.90m), item));
    }

    [Fact]
    public void Item_missing_from_catalog_is_rejected()
    {
        Assert.Equal(OrderLineRejection.UnknownItem, OrderLineRules.Check(Restaurant, new(Guid.NewGuid(), 11.90m), null));
    }

    [Fact]
    public void Item_that_does_not_match_the_requested_id_is_rejected()
    {
        var item = Item();

        Assert.Equal(OrderLineRejection.UnknownItem, OrderLineRules.Check(Restaurant, new(Guid.NewGuid(), 11.90m), item));
    }

    [Fact]
    public void Item_of_another_restaurant_is_rejected()
    {
        var item = Item(restaurantId: Guid.NewGuid());

        Assert.Equal(OrderLineRejection.OtherRestaurant, OrderLineRules.Check(Restaurant, new(item.Id, 11.90m), item));
    }

    [Fact]
    public void Unavailable_item_is_rejected()
    {
        var item = Item(isAvailable: false);

        Assert.Equal(OrderLineRejection.Unavailable, OrderLineRules.Check(Restaurant, new(item.Id, 11.90m), item));
    }

    [Theory]
    [InlineData(11.89)]
    [InlineData(11.91)]
    [InlineData(0)]
    [InlineData(-11.90)]
    public void Price_different_from_catalog_is_rejected(decimal seenPrice)
    {
        var item = Item(price: 11.90m);

        Assert.Equal(OrderLineRejection.PriceChanged, OrderLineRules.Check(Restaurant, new(item.Id, seenPrice), item));
    }

    [Fact]
    public void Price_with_a_different_scale_but_same_value_is_accepted()
    {
        var item = Item(price: 11.90m);

        Assert.Null(OrderLineRules.Check(Restaurant, new(item.Id, 11.9m), item));
    }

    [Fact]
    public void Restaurant_is_checked_before_availability_and_price()
    {
        // Un article d'un autre restaurant, indisponible et au mauvais prix : la raison donnée est le restaurant.
        var item = Item(price: 5m, isAvailable: false, restaurantId: Guid.NewGuid());

        Assert.Equal(OrderLineRejection.OtherRestaurant, OrderLineRules.Check(Restaurant, new(item.Id, 99m), item));
    }

    [Fact]
    public void CheckAll_returns_only_rejected_lines_with_their_reason()
    {
        var ok = Item();
        var unavailable = Item(isAvailable: false);
        var catalog = new Dictionary<Guid, MenuItem> { [ok.Id] = ok, [unavailable.Id] = unavailable };
        var unknown = Guid.NewGuid();

        var rejected = OrderLineRules.CheckAll(
            Restaurant,
            [new(ok.Id, 11.90m), new(unavailable.Id, 11.90m), new(unknown, 3m), new(ok.Id, 1m)],
            catalog);

        Assert.Equal(
            [
                (new OrderLineRequest(unavailable.Id, 11.90m), OrderLineRejection.Unavailable),
                (new OrderLineRequest(unknown, 3m), OrderLineRejection.UnknownItem),
                (new OrderLineRequest(ok.Id, 1m), OrderLineRejection.PriceChanged),
            ],
            rejected);
    }

    [Fact]
    public void CheckAll_accepts_an_order_whose_lines_are_all_valid()
    {
        var a = Item();
        var b = Item(price: 3.50m);

        var rejected = OrderLineRules.CheckAll(
            Restaurant, [new(a.Id, 11.90m), new(b.Id, 3.50m)], new Dictionary<Guid, MenuItem> { [a.Id] = a, [b.Id] = b });

        Assert.Empty(rejected);
    }
}
