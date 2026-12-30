using OrderService.Domain;

namespace OrderService.Tests;

public class OrderTests
{
    private const string Customer = "6f1c2a9e-0b7d-4c55-9a51-3d2f8e7b1c40";
    private static readonly Guid Restaurant = Guid.Parse("0b6f4a1e-6d0a-4c39-9b1e-2f6f7d1d2a01");
    private static readonly Guid Burger = Guid.Parse("3c1e6f2a-1b2c-4d3e-8f90-0a1b2c3d4e01");
    private static readonly Guid Fries = Guid.Parse("3c1e6f2a-1b2c-4d3e-8f90-0a1b2c3d4e02");
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 30, 0, TimeSpan.Zero);

    private static OrderLine BurgerLine(int quantity = 2, decimal price = 11.90m) => new(Burger, "Burger classique", price, quantity);

    private static OrderLine FriesLine(int quantity = 1) => new(Fries, "Frites", 3.50m, quantity);

    private static Order Place(params OrderLine[] lines) => Order.Place(Customer, Restaurant, TestDelivery.Lille, lines, Now);

    private static OrderRuleViolation Violation(Func<Order> place) =>
        Assert.Throws<OrderRuleException>(() => place()).Violation;

    [Fact]
    public void A_new_order_waits_for_payment_and_belongs_to_its_customer_and_restaurant()
    {
        var order = Place(BurgerLine());

        Assert.Equal(OrderStatus.PendingPayment, order.Status);
        Assert.Equal(Customer, order.CustomerId);
        Assert.Equal(Restaurant, order.RestaurantId);
        Assert.Equal(Now, order.CreatedAt);
        Assert.NotEqual(Guid.Empty, order.Id);
        Assert.All(order.Items, item => Assert.Equal(order.Id, item.OrderId));
    }

    [Fact]
    public void The_total_is_the_sum_of_unit_price_times_quantity()
    {
        var order = Place(BurgerLine(quantity: 2), FriesLine(quantity: 3));

        // 2 × 11,90 + 3 × 3,50 = 23,80 + 10,50
        Assert.Equal(34.30m, order.TotalAmount);
        Assert.Equal(23.80m, order.Items.Single(i => i.MenuItemId == Burger).LineTotal);
        Assert.True(order.HasConsistentTotal());
    }

    [Fact]
    public void The_total_has_no_floating_point_rounding()
    {
        // En double, 0.1 × 3 vaut 0.30000000000000004.
        var order = Place(new OrderLine(Burger, "Sauce", 0.10m, 3));

        Assert.Equal(0.30m, order.TotalAmount);
    }

    [Fact]
    public void Label_and_unit_price_are_copied_from_the_line_at_order_time()
    {
        var order = Place(BurgerLine(price: 11.90m) with { ProductName = "  Burger classique  " });

        var item = Assert.Single(order.Items);
        Assert.Equal("Burger classique", item.ProductName);
        Assert.Equal(11.90m, item.UnitPrice);
        Assert.Equal(2, item.Quantity);
        Assert.Equal(Burger, item.MenuItemId);
    }

    [Fact]
    public void An_empty_order_is_refused()
    {
        Assert.Equal(OrderRuleViolation.EmptyOrder, Violation(() => Place()));
    }

    [Fact]
    public void Too_many_lines_are_refused()
    {
        var lines = Enumerable.Range(0, OrderLimits.MaxLines + 1)
            .Select(_ => new OrderLine(Guid.NewGuid(), "Produit", 1m, 1))
            .ToArray();

        Assert.Equal(OrderRuleViolation.TooManyLines, Violation(() => Place(lines)));
    }

    [Fact]
    public void The_same_menu_item_on_two_lines_is_refused()
    {
        Assert.Equal(OrderRuleViolation.DuplicateMenuItem, Violation(() => Place(BurgerLine(1), BurgerLine(2))));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(OrderLimits.MaxQuantity + 1)]
    public void A_quantity_out_of_range_is_refused(int quantity)
    {
        Assert.Equal(OrderRuleViolation.InvalidQuantity, Violation(() => Place(BurgerLine(quantity))));
    }

    [Fact]
    public void The_maximum_quantity_is_accepted()
    {
        Assert.Equal(OrderLimits.MaxQuantity, Place(BurgerLine(OrderLimits.MaxQuantity)).Items.Single().Quantity);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-11.90")]
    [InlineData("11.905")]
    [InlineData("100000000")]
    public void A_unit_price_that_is_not_positive_euros_and_cents_is_refused(string price)
    {
        Assert.Equal(OrderRuleViolation.InvalidUnitPrice, Violation(() => Place(BurgerLine(price: decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture)))));
    }

    [Fact]
    public void A_price_written_with_one_decimal_is_accepted()
    {
        Assert.Equal(23.80m, Place(BurgerLine(price: 11.9m)).TotalAmount);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_missing_label_is_refused(string name)
    {
        Assert.Equal(OrderRuleViolation.MissingProductName, Violation(() => Place(BurgerLine() with { ProductName = name })));
    }

    [Fact]
    public void A_label_longer_than_the_column_is_refused()
    {
        var name = new string('a', OrderLimits.MaxProductNameLength + 1);
        Assert.Equal(OrderRuleViolation.MissingProductName, Violation(() => Place(BurgerLine() with { ProductName = name })));
    }

    [Fact]
    public void A_line_without_menu_item_is_refused()
    {
        Assert.Equal(OrderRuleViolation.MissingMenuItem, Violation(() => Place(BurgerLine() with { MenuItemId = Guid.Empty })));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void An_order_without_customer_is_refused(string customer)
    {
        Assert.Equal(OrderRuleViolation.MissingCustomer, Violation(() => Order.Place(customer, Restaurant, TestDelivery.Lille, [BurgerLine()], Now)));
    }

    [Fact]
    public void An_order_without_restaurant_is_refused()
    {
        Assert.Equal(OrderRuleViolation.MissingRestaurant, Violation(() => Order.Place(Customer, Guid.Empty, TestDelivery.Lille, [BurgerLine()], Now)));
    }

    [Fact]
    public void The_total_seen_by_the_customer_is_accepted_when_it_matches()
    {
        var order = Order.Place(Customer, Restaurant, TestDelivery.Lille, [BurgerLine(2)], Now, expectedTotal: 23.8m);

        Assert.Equal(23.80m, order.TotalAmount);
    }

    [Fact]
    public void A_total_seen_by_the_customer_that_differs_is_refused()
    {
        Assert.Equal(
            OrderRuleViolation.TotalMismatch,
            Violation(() => Order.Place(Customer, Restaurant, TestDelivery.Lille, [BurgerLine(2)], Now, expectedTotal: 23.79m)));
    }

    [Fact]
    public void The_creation_date_is_stored_in_utc()
    {
        var paris = new DateTimeOffset(2026, 12, 18, 13, 30, 0, TimeSpan.FromHours(1));

        var order = Order.Place(Customer, Restaurant, TestDelivery.Lille, [BurgerLine()], paris);

        Assert.Equal(TimeSpan.Zero, order.CreatedAt.Offset);
        Assert.Equal(paris, order.CreatedAt);
    }

    // --- Restaurant et adresses, figés à la commande (D-22) ---------------------------------

    [Fact]
    public void The_order_keeps_the_restaurant_and_both_addresses()
    {
        var order = Place(BurgerLine());

        Assert.Equal("GoodFood Lille Centre", order.RestaurantName);
        Assert.Equal(TestDelivery.LillePickup, order.PickupAddress);
        Assert.Equal(TestDelivery.CustomerAddress, order.DeliveryAddress);
    }

    [Fact]
    public void An_order_without_delivery_address_is_refused()
    {
        Assert.Equal(
            OrderRuleViolation.MissingDeliveryAddress,
            Violation(() => Order.Place(Customer, Restaurant, TestDelivery.To(null), [BurgerLine()], Now)));
    }

    public static TheoryData<PostalAddress> IncompleteAddresses => new()
    {
        TestDelivery.CustomerAddress with { Street = " " },
        TestDelivery.CustomerAddress with { PostalCode = null },
        TestDelivery.CustomerAddress with { PostalCode = "123" },
        TestDelivery.CustomerAddress with { City = "" },
        TestDelivery.CustomerAddress with { Country = null },
        TestDelivery.CustomerAddress with { Country = "DE" },
        TestDelivery.CustomerAddress with { Street = new string('a', OrderLimits.MaxStreetLength + 1) },
        TestDelivery.CustomerAddress with { Instructions = new string('a', OrderLimits.MaxInstructionsLength + 1) },
    };

    [Theory]
    [MemberData(nameof(IncompleteAddresses))]
    public void An_incomplete_or_foreign_delivery_address_is_refused(PostalAddress address)
    {
        Assert.Equal(
            OrderRuleViolation.InvalidDeliveryAddress,
            Violation(() => Order.Place(Customer, Restaurant, TestDelivery.To(address), [BurgerLine()], Now)));
    }

    [Fact]
    public void The_delivery_address_is_tidied()
    {
        var typed = new PostalAddress("  8 place du Théâtre ", " 59800", "Lille ", "fr", "   ");

        var order = Order.Place(Customer, Restaurant, TestDelivery.To(typed), [BurgerLine()], Now);

        Assert.Equal(new PostalAddress("8 place du Théâtre", "59800", "Lille", "FR", null), order.DeliveryAddress);
    }

    [Fact]
    public void A_restaurant_without_address_in_the_catalog_is_refused()
    {
        var withoutAddress = TestDelivery.Lille with { PickupAddress = TestDelivery.LillePickup with { Street = "" } };

        Assert.Equal(
            OrderRuleViolation.InvalidPickupAddress,
            Violation(() => Order.Place(Customer, Restaurant, withoutAddress, [BurgerLine()], Now)));
    }
}
