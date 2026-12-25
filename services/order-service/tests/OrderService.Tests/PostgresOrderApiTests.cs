using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderService.Api;
using OrderService.Data;
using Testcontainers.PostgreSql;
using static OrderService.Tests.FakeCatalog;
using static OrderService.Tests.OrderApiFactoryBase;

namespace OrderService.Tests;

/// <summary>API branchée sur un vrai PostgreSQL (Docker requis), schéma créé par les vraies migrations.</summary>
public class PostgresOrderApiFactory : OrderApiFactoryBase, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder(PostgresOrderDatabase.PostgresImage).Build();

    protected override string ConnectionString => _postgres.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<OrderDbContext>().Database.MigrateAsync();
    }

    public async Task<int> CountOrdersAsync()
    {
        using var scope = Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<OrderDbContext>().Orders.CountAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }
}

[Trait("Category", "Integration")]
public class PostgresOrderApiTests(PostgresOrderApiFactory factory) : IClassFixture<PostgresOrderApiFactory>
{
    private static object Cart() => new
    {
        restaurantId = Lille,
        items = new[] { new { menuItemId = LilleBurger, quantity = 2 }, new { menuItemId = LilleFries, quantity = 1 } },
        deliveryAddress = TestDelivery.CustomerAddressJson,
    };

    private async Task<HttpResponseMessage> PostAsync(string customer, string idempotencyKey)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/orders") { Content = JsonContent.Create(Cart()) };
        request.Headers.Add(OrderEndpoints.IdempotencyKeyHeader, idempotencyKey);
        return await factory.CreateClientFor(customer, "CUSTOMER").SendAsync(request);
    }

    [Fact]
    public async Task An_order_created_through_the_api_reads_back_from_postgres()
    {
        var created = await PostAsync(Alice, Guid.NewGuid().ToString());
        var placed = (await created.Content.ReadFromJsonAsync<OrderResponse>())!;

        var read = await factory.CreateClientFor(Alice, "CUSTOMER").GetFromJsonAsync<OrderResponse>($"/orders/{placed.Id}");

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(27.30m, read!.TotalAmount);
        Assert.Equal("PENDING_PAYMENT", read.Status);
        Assert.Equal(placed.Items, read.Items);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await factory.CreateClientFor(Bob, "CUSTOMER").GetAsync($"/orders/{placed.Id}")).StatusCode);
    }

    [Fact]
    public async Task Simultaneous_requests_with_the_same_key_create_one_order()
    {
        var key = Guid.NewGuid().ToString();
        var before = await factory.CountOrdersAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => PostAsync(Bob, key)));

        Assert.All(responses, r => Assert.True(r.IsSuccessStatusCode, $"Statut inattendu : {r.StatusCode}"));
        var ids = await Task.WhenAll(responses.Select(async r => (await r.Content.ReadFromJsonAsync<OrderResponse>())!.Id));
        Assert.Single(ids.Distinct());
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(before + 1, await factory.CountOrdersAsync());
    }
}
