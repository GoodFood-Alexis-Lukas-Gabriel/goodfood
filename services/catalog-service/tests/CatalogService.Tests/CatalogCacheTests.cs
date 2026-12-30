using System.Net.Http.Json;
using CatalogService.Api;
using CatalogService.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CatalogService.Tests;

/// <summary>
/// Cache des lectures sans Redis (GF-106) : sans ConnectionStrings__Redis, le service démarre et
/// garde les lectures dans sa mémoire. Les tests avec un vrai Redis sont dans RedisCacheTests.
/// Fabrique à part : ces tests changent un prix dans la base.
/// </summary>
public class CatalogCacheTests(CatalogApiFactory factory) : IClassFixture<CatalogApiFactory>
{
    [Fact]
    public async Task Service_without_redis_says_so_at_startup_and_answers()
    {
        var logs = new CollectingLoggerProvider();
        using var app = factory.WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", CatalogApiFactoryBase.CreateToken(["CUSTOMER"]));

        var restaurants = await client.GetFromJsonAsync<List<RestaurantResponse>>("/restaurants");

        Assert.Equal(CatalogSeedData.Restaurants().Count, restaurants!.Count);
        Assert.Contains(logs.Messages, m => m.StartsWith("Cache Redis : non"));
    }

    [Fact]
    public async Task A_menu_read_twice_is_read_from_the_database_once_until_its_entry_is_removed()
    {
        var client = factory.CreateClientWithRoles("CUSTOMER");
        var menuPath = $"/restaurants/{CatalogSeedData.BruxellesRestaurantId}/menu";
        var firstPrice = BurgerPrice(await client.GetFromJsonAsync<List<MenuItemResponse>>(menuPath));

        var newPrice = firstPrice + 1m;
        await SetBurgerPriceInBruxelles(newPrice);
        var cachedPrice = BurgerPrice(await client.GetFromJsonAsync<List<MenuItemResponse>>(menuPath));

        await factory.Services.GetRequiredService<HybridCache>().RemoveAsync(CatalogCache.MenuKey(CatalogSeedData.BruxellesRestaurantId));
        var priceAfterRemove = BurgerPrice(await client.GetFromJsonAsync<List<MenuItemResponse>>(menuPath));

        Assert.Equal(firstPrice, cachedPrice);
        Assert.Equal(newPrice, priceAfterRemove);
    }

    private static decimal BurgerPrice(List<MenuItemResponse>? menu) =>
        menu!.Single(m => m.ProductId == CatalogSeedData.ClassicBurgerId).Price;

    private async Task SetBurgerPriceInBruxelles(decimal price)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        var burger = await db.MenuItems.SingleAsync(m =>
            m.RestaurantId == CatalogSeedData.BruxellesRestaurantId && m.ProductId == CatalogSeedData.ClassicBurgerId);
        burger.Price = price;
        await db.SaveChangesAsync();
    }
}
