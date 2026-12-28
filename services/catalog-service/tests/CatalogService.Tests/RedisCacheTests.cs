using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using CatalogService.Api;
using CatalogService.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.Redis;

namespace CatalogService.Tests;

/// <summary>
/// API branchée sur un vrai PostgreSQL et un vrai Redis, dans des conteneurs jetables (Docker requis).
/// </summary>
public class RedisCatalogApiFactory : PostgresCatalogApiFactory
{
    // Même image que celle que GF-105 installe dans le cluster.
    public const string RedisImage = "redis:8.12.2-alpine";

    // Délais courts, comme l'adresse donnée en déploiement (GF-105) : Redis coupé, la lecture passe vite à la base.
    private const string ShortTimeouts = "abortConnect=false,connectRetry=1,connectTimeout=500,syncTimeout=250";

    private readonly RedisContainer _redis = new RedisBuilder(RedisImage).Build();

    public override async Task InitializeAsync()
    {
        await _redis.StartAsync();
        await base.InitializeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting($"ConnectionStrings:{CatalogCache.ConnectionStringName}", $"{_redis.GetConnectionString()},{ShortTimeouts}");
    }

    /// <summary>Une autre copie de Catalog : même base et même Redis, mais sa propre mémoire.</summary>
    public WebApplicationFactory<Program> AnotherCopy() => WithWebHostBuilder(_ => { });

    /// <summary>Arrête Redis, pour tester le service sans son cache.</summary>
    public Task StopRedisAsync() => _redis.StopAsync();

    /// <summary>Change le prix d'une ligne de carte directement dans la base, sans passer par le cache.</summary>
    public async Task SetPriceAsync(Guid restaurantId, Guid productId, decimal price)
    {
        await using var db = NewDbContext();
        await db.MenuItems
            .Where(m => m.RestaurantId == restaurantId && m.ProductId == productId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(m => m.Price, price));
    }

    protected override async Task DisposeContainersAsync()
    {
        await base.DisposeContainersAsync();
        await _redis.DisposeAsync();
    }
}

[Trait("Category", "Integration")]
public class RedisCacheTests(RedisCatalogApiFactory factory) : IClassFixture<RedisCatalogApiFactory>
{
    private static readonly Guid Restaurant = CatalogSeedData.LilleRestaurantId;
    private static readonly string MenuPath = $"/restaurants/{Restaurant}/menu";

    [Fact]
    public async Task Copies_of_catalog_share_one_database_read_through_redis_until_the_entry_is_removed()
    {
        var firstCopy = factory.CreateClientWithRoles("CUSTOMER");
        var firstPrice = BurgerPrice(await firstCopy.GetFromJsonAsync<List<MenuItemResponse>>(MenuPath));

        var newPrice = firstPrice + 1m;
        await factory.SetPriceAsync(Restaurant, CatalogSeedData.ClassicBurgerId, newPrice);

        // La seconde copie n'a rien en mémoire : si elle lisait la base, elle verrait le nouveau prix.
        using var secondCopy = factory.AnotherCopy();
        var secondClient = WithCustomerToken(secondCopy.CreateClient());
        var priceFromRedis = BurgerPrice(await secondClient.GetFromJsonAsync<List<MenuItemResponse>>(MenuPath));

        await secondCopy.Services.GetRequiredService<HybridCache>().RemoveAsync(CatalogCache.MenuKey(Restaurant));
        var priceAfterRemove = BurgerPrice(await secondClient.GetFromJsonAsync<List<MenuItemResponse>>(MenuPath));

        Assert.Equal(firstPrice, priceFromRedis);
        Assert.Equal(newPrice, priceAfterRemove);
    }

    private static decimal BurgerPrice(List<MenuItemResponse>? menu) =>
        menu!.Single(m => m.ProductId == CatalogSeedData.ClassicBurgerId).Price;

    private static HttpClient WithCustomerToken(HttpClient client)
    {
        client.DefaultRequestHeaders.Authorization = new("Bearer", CatalogApiFactoryBase.CreateToken(["CUSTOMER"]));
        return client;
    }
}

/// <summary>
/// Redis en panne : Catalog lit sa base et répond avant les 5 s qu'Order lui laisse.
/// Fabrique à part : ce test arrête Redis.
/// </summary>
[Trait("Category", "Integration")]
public class RedisUnavailableTests(RedisCatalogApiFactory factory) : IClassFixture<RedisCatalogApiFactory>
{
    private static readonly TimeSpan OrderTimeout = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task Menu_is_still_served_from_the_database_quickly_when_redis_stops()
    {
        var client = factory.CreateClientWithRoles("CUSTOMER");
        // Une première lecture ouvre la connexion à Redis, comme sur un service déjà en route.
        await client.GetAsync("/restaurants");

        await factory.StopRedisAsync();

        var firstRead = await TimedGet(client, $"/restaurants/{CatalogSeedData.BruxellesRestaurantId}/menu");
        var secondRead = await TimedGet(client, $"/restaurants/{CatalogSeedData.LilleRestaurantId}/menu");

        Assert.Equal(HttpStatusCode.OK, firstRead.Status);
        Assert.Equal(HttpStatusCode.OK, secondRead.Status);
        Assert.True(firstRead.Duration < OrderTimeout, $"Première lecture sans Redis : {firstRead.Duration}");
        Assert.True(secondRead.Duration < OrderTimeout, $"Seconde lecture sans Redis : {secondRead.Duration}");
        // Redis ne compte pas dans « ready » : sa panne ne retire pas les copies de Catalog.
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready")).StatusCode);
    }

    private static async Task<(HttpStatusCode Status, TimeSpan Duration)> TimedGet(HttpClient client, string path)
    {
        var stopwatch = Stopwatch.StartNew();
        var response = await client.GetAsync(path);
        return (response.StatusCode, stopwatch.Elapsed);
    }
}
