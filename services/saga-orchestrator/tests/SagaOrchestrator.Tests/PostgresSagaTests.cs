using Microsoft.EntityFrameworkCore;
using Npgsql;
using SagaOrchestrator.Data;
using SagaOrchestrator.Domain;
using Testcontainers.PostgreSql;

namespace SagaOrchestrator.Tests;

/// <summary>Base PostgreSQL jetable (Testcontainers, Docker requis), créée par les vraies migrations.</summary>
public class PostgresSagaDatabase : IAsyncLifetime
{
    // Même version majeure que Catalog et Order, et que celle à déployer dans Minikube (GF-72).
    public const string PostgresImage = "postgres:17-alpine";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder(PostgresImage).Build();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await using var db = NewDbContext();
        await db.Database.MigrateAsync();
    }

    public SagaDbContext NewDbContext()
    {
        var options = new DbContextOptionsBuilder<SagaDbContext>();
        SagaDatabase.Configure(options, _postgres.GetConnectionString());
        return new SagaDbContext(options.Options);
    }

    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();
}

/// <summary>
/// L'état de la Saga survit à un redémarrage : il est relu de PostgreSQL (Docker requis).
/// Pour lancer seulement les tests rapides : dotnet test --filter "Category!=Integration".
/// </summary>
[Trait("Category", "Integration")]
public class PostgresSagaTests(PostgresSagaDatabase database) : IClassFixture<PostgresSagaDatabase>
{
    // Microsecondes seulement : c'est la précision de timestamptz.
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 12, 30, 0, TimeSpan.Zero);
    private static readonly SagaTimeouts Timeouts = new();

    private static PlacedOrder NewOrder() => new(
        Guid.NewGuid(),
        "c0a8012e-demo-parcours-1",
        "6f1c2a9e-0b7d-4c55-9a51-3d2f8e7b1c40",
        Guid.Parse("0b6f1c2a-0001-4000-8000-000000000001"),
        27.30m,
        "EUR",
        new DeliveryRequest
        {
            RestaurantName = "GoodFood Lille Centre",
            PickupAddress = new PostalAddress("12 rue Faidherbe", null, "Lille", null),
            DeliveryAddress = new PostalAddress("8 place du Théâtre", "59800", "Lille", "FR", "3e étage, digicode"),
        });

    private async Task<OrderSaga> SaveAsync(OrderSaga saga)
    {
        await using var db = database.NewDbContext();
        db.Sagas.Add(saga);
        await db.SaveChangesAsync();
        return saga;
    }

    private async Task<OrderSaga> ReadAsync(Guid orderId)
    {
        await using var db = database.NewDbContext();
        return await db.Sagas.SingleAsync(s => s.OrderId == orderId);
    }

    [Fact]
    public async Task Migrations_on_a_blank_database_leave_nothing_pending()
    {
        await using var db = database.NewDbContext();

        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
    }

    [Fact]
    public async Task A_saga_reads_back_with_its_state_deadline_and_delivery_request()
    {
        var order = NewOrder();
        var (saga, start) = OrderSaga.Start(order, Now, Timeouts);
        await SaveAsync(saga);

        var read = await ReadAsync(order.OrderId);

        Assert.Equal(SagaState.PaymentPending, read.State);
        Assert.Equal(order.Delivery, read.Delivery);
        Assert.Equal((27.30m, "EUR"), (read.Amount, read.Currency));
        Assert.Equal((1, Now + Timeouts.StepTimeout), (read.Attempt, read.Deadline));
        Assert.Equal(Assert.Single(start.Commands).CommandId, read.PendingCommandId);
    }

    [Fact]
    public async Task A_saga_moves_on_after_a_restart_from_what_was_stored()
    {
        var order = NewOrder();
        await SaveAsync(OrderSaga.Start(order, Now, Timeouts).Saga);

        // Un autre pod, ou le même après un redémarrage : il ne connaît que la base.
        await using (var db = database.NewDbContext())
        {
            var stored = await db.Sagas.SingleAsync(s => s.OrderId == order.OrderId);
            var step = stored.OnPaymentAuthorized(Guid.NewGuid(), Now, Timeouts);
            Assert.Equal(order.Delivery, Assert.IsType<CreateDelivery>(Assert.Single(step.Commands)).Delivery);
            await db.SaveChangesAsync();
        }

        Assert.Equal(SagaState.DeliveryPending, (await ReadAsync(order.OrderId)).State);
    }

    [Fact]
    public async Task The_state_is_stored_as_its_code()
    {
        var saga = await SaveAsync(OrderSaga.Start(NewOrder(), Now, Timeouts).Saga);

        await using var db = database.NewDbContext();
        var code = await db.Database
            .SqlQuery<string>($"SELECT state AS \"Value\" FROM order_sagas WHERE order_id = {saga.OrderId}")
            .SingleAsync();

        Assert.Equal("PAYMENT_PENDING", code);
    }

    [Fact]
    public async Task The_database_refuses_an_unknown_state()
    {
        var saga = await SaveAsync(OrderSaga.Start(NewOrder(), Now, Timeouts).Saga);

        await using var db = database.NewDbContext();
        var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlAsync(
            $"UPDATE order_sagas SET state = 'PAID' WHERE order_id = {saga.OrderId}"));

        Assert.Equal("ck_order_sagas_state_known", error.ConstraintName);
    }

    [Fact]
    public async Task Overdue_sagas_are_found_by_their_deadline_and_finished_ones_are_not()
    {
        var overdue = await SaveAsync(OrderSaga.Start(NewOrder(), Now, Timeouts).Saga);
        var notYet = await SaveAsync(OrderSaga.Start(NewOrder(), Now.AddMinutes(5), Timeouts).Saga);
        var cancelled = OrderSaga.Start(NewOrder(), Now, Timeouts).Saga;
        cancelled.OnPaymentFailed(Guid.NewGuid(), "DECLINED", "card_declined", Now);
        await SaveAsync(cancelled);

        await using var db = database.NewDbContext();
        var checkTime = Now + Timeouts.StepTimeout;
        var due = await db.Sagas.Where(s => s.Deadline <= checkTime).Select(s => s.OrderId).ToListAsync();

        Assert.Contains(overdue.OrderId, due);
        Assert.DoesNotContain(notYet.OrderId, due);
        Assert.DoesNotContain(cancelled.OrderId, due);
    }
}
