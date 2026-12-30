using Microsoft.EntityFrameworkCore;
using Npgsql;
using OrderService.Data;
using OrderService.Domain;
using Testcontainers.PostgreSql;

namespace OrderService.Tests;

/// <summary>Base PostgreSQL jetable (Testcontainers, Docker requis), créée par les vraies migrations.</summary>
public class PostgresOrderDatabase : IAsyncLifetime
{
    // Même version majeure que Catalog et que celle à déployer dans Minikube (à aligner avec GF-72).
    public const string PostgresImage = "postgres:17-alpine";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder(PostgresImage).Build();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await using var db = NewDbContext();
        await db.Database.MigrateAsync();
    }

    public OrderDbContext NewDbContext()
    {
        var options = new DbContextOptionsBuilder<OrderDbContext>();
        OrderDatabase.Configure(options, _postgres.GetConnectionString());
        return new OrderDbContext(options.Options);
    }

    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();
}

/// <summary>
/// Migrations et contraintes sur un vrai PostgreSQL (Docker requis).
/// Pour lancer seulement les tests rapides : dotnet test --filter "Category!=Integration".
/// </summary>
[Trait("Category", "Integration")]
public class PostgresOrderTests(PostgresOrderDatabase database) : IClassFixture<PostgresOrderDatabase>
{
    private static readonly Guid Restaurant = Guid.Parse("0b6f4a1e-6d0a-4c39-9b1e-2f6f7d1d2a01");

    private static Order NewOrder() => Order.Place(
        "6f1c2a9e-0b7d-4c55-9a51-3d2f8e7b1c40",
        Restaurant,
        TestDelivery.Lille,
        [new OrderLine(Guid.NewGuid(), "Burger classique", 11.90m, 2), new OrderLine(Guid.NewGuid(), "Frites", 3.50m, 1)],
        DateTimeOffset.UtcNow);

    private async Task<Order> SaveAsync(Order order)
    {
        await using var db = database.NewDbContext();
        db.Orders.Add(order);
        await db.SaveChangesAsync();
        return order;
    }

    private static string SqlState(DbUpdateException error) =>
        Assert.IsType<PostgresException>(error.InnerException).SqlState;

    private async Task<string> SqlStateOfAsync(FormattableString sql)
    {
        await using var db = database.NewDbContext();
        var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlAsync(sql));
        return error.SqlState;
    }

    [Fact]
    public async Task Migrations_on_a_blank_database_leave_nothing_pending()
    {
        await using var db = database.NewDbContext();

        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
    }

    [Fact]
    public async Task An_order_reads_back_with_its_frozen_lines_status_and_total()
    {
        var placed = await SaveAsync(NewOrder());

        await using var db = database.NewDbContext();
        var read = await db.Orders.Include(o => o.Items).SingleAsync(o => o.Id == placed.Id);

        Assert.Equal(OrderStatus.PendingPayment, read.Status);
        Assert.Equal(27.30m, read.TotalAmount);
        Assert.True(read.HasConsistentTotal());
        Assert.Equal(placed.CreatedAt.ToUnixTimeMilliseconds(), read.CreatedAt.ToUnixTimeMilliseconds());
        Assert.Equal(
            placed.Items.Select(i => (i.MenuItemId, i.ProductName, i.UnitPrice, i.Quantity)).OrderBy(i => i.ProductName),
            read.Items.Select(i => (i.MenuItemId, i.ProductName, i.UnitPrice, i.Quantity)).OrderBy(i => i.ProductName));
        Assert.Equal("GoodFood Lille Centre", read.RestaurantName);
        Assert.Equal(TestDelivery.LillePickup, read.PickupAddress);
        Assert.Equal(TestDelivery.CustomerAddress, read.DeliveryAddress);
    }

    [Fact]
    public async Task The_database_refuses_a_delivery_country_outside_the_franchise()
    {
        var placed = await SaveAsync(NewOrder());

        await using var db = database.NewDbContext();
        var error = await Assert.ThrowsAsync<Npgsql.PostgresException>(() => db.Database.ExecuteSqlAsync(
            $"UPDATE orders SET delivery_address_country = 'DE' WHERE id = {placed.Id}"));

        Assert.Equal("ck_orders_delivery_address_country", error.ConstraintName);
    }

    [Fact]
    public async Task The_status_is_stored_as_its_code()
    {
        var placed = await SaveAsync(NewOrder());

        await using var db = database.NewDbContext();
        var status = await db.Database
            .SqlQuery<string>($"SELECT status AS \"Value\" FROM orders WHERE id = {placed.Id}")
            .SingleAsync();

        Assert.Equal("PENDING_PAYMENT", status);
    }

    [Fact]
    public async Task The_database_refuses_an_unknown_status()
    {
        var placed = await SaveAsync(NewOrder());

        Assert.Equal(
            PostgresErrorCodes.CheckViolation,
            await SqlStateOfAsync($"UPDATE orders SET status = 'SHIPPED' WHERE id = {placed.Id}"));
    }

    [Fact]
    public async Task The_database_refuses_a_total_that_is_not_positive()
    {
        var placed = await SaveAsync(NewOrder());

        Assert.Equal(
            PostgresErrorCodes.CheckViolation,
            await SqlStateOfAsync($"UPDATE orders SET total_amount = 0 WHERE id = {placed.Id}"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(OrderLimits.MaxQuantity + 1)]
    public async Task The_database_refuses_a_quantity_out_of_range(int quantity)
    {
        var placed = await SaveAsync(NewOrder());

        Assert.Equal(
            PostgresErrorCodes.CheckViolation,
            await SqlStateOfAsync($"UPDATE order_items SET quantity = {quantity} WHERE order_id = {placed.Id}"));
    }

    [Fact]
    public async Task The_database_refuses_a_unit_price_that_is_not_positive()
    {
        var placed = await SaveAsync(NewOrder());

        Assert.Equal(
            PostgresErrorCodes.CheckViolation,
            await SqlStateOfAsync($"UPDATE order_items SET unit_price = 0 WHERE order_id = {placed.Id}"));
    }

    [Fact]
    public async Task The_database_refuses_the_same_menu_item_twice_in_an_order()
    {
        var placed = await SaveAsync(NewOrder());
        var first = placed.Items[0];

        Assert.Equal(
            PostgresErrorCodes.UniqueViolation,
            await SqlStateOfAsync(
                $"INSERT INTO order_items (id, order_id, menu_item_id, product_name, unit_price, quantity) VALUES ({Guid.NewGuid()}, {placed.Id}, {first.MenuItemId}, 'Doublon', 1, 1)"));
    }

    [Fact]
    public async Task The_database_refuses_a_line_without_order()
    {
        Assert.Equal(
            PostgresErrorCodes.ForeignKeyViolation,
            await SqlStateOfAsync(
                $"INSERT INTO order_items (id, order_id, menu_item_id, product_name, unit_price, quantity) VALUES ({Guid.NewGuid()}, {Guid.NewGuid()}, {Guid.NewGuid()}, 'Orpheline', 1, 1)"));
    }

    [Fact]
    public async Task A_line_changed_outside_the_domain_is_caught_by_the_total_check()
    {
        // Ce que le domaine refuse (11,905) mais qu'un SQL direct passe : numeric(10,2) l'arrondit à 11,91.
        var placed = await SaveAsync(NewOrder());
        await using var db = database.NewDbContext();
        await db.Database.ExecuteSqlAsync($"UPDATE order_items SET unit_price = 11.905 WHERE order_id = {placed.Id} AND quantity = 2");
        var read = await db.Orders.Include(o => o.Items).SingleAsync(o => o.Id == placed.Id);

        Assert.Equal(11.91m, read.Items.Single(i => i.Quantity == 2).UnitPrice);
        Assert.False(read.HasConsistentTotal());
    }

    [Fact]
    public async Task Deleting_an_order_deletes_its_lines()
    {
        var placed = await SaveAsync(NewOrder());

        await using var db = database.NewDbContext();
        await db.Orders.Where(o => o.Id == placed.Id).ExecuteDeleteAsync();

        Assert.Equal(0, await db.OrderItems.CountAsync(i => i.OrderId == placed.Id));
    }
}
