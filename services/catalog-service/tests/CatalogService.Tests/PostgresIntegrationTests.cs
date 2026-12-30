using System.Net;
using System.Net.Http.Json;
using CatalogService.Api;
using CatalogService.Data;
using CatalogService.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CatalogService.Tests;

/// <summary>
/// Migrations, contraintes et API sur un vrai PostgreSQL (Docker requis).
/// Pour lancer seulement les tests rapides : dotnet test --filter "Category!=Integration".
/// </summary>
[Trait("Category", "Integration")]
public class PostgresIntegrationTests(PostgresCatalogApiFactory factory) : IClassFixture<PostgresCatalogApiFactory>
{
    [Fact]
    public async Task Migrations_on_a_blank_database_create_the_schema_and_load_the_demo_catalog()
    {
        await using var db = factory.NewDbContext();

        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.Equal(CatalogSeedData.Restaurants().Count, await db.Restaurants.CountAsync());
        Assert.Equal(CatalogSeedData.Products().Count, await db.Products.CountAsync());
        Assert.Equal(CatalogSeedData.MenuItems().Count, await db.MenuItems.CountAsync());
    }

    [Fact]
    public async Task Running_migrations_again_does_not_duplicate_the_demo_catalog()
    {
        await factory.MigrateAsync();
        await factory.MigrateAsync();

        await using var db = factory.NewDbContext();
        Assert.Equal(CatalogSeedData.MenuItems().Count, await db.MenuItems.CountAsync());
    }

    [Fact]
    public async Task Database_refuses_a_price_that_is_not_positive()
    {
        await using var db = factory.NewDbContext();
        db.MenuItems.Add(new MenuItem
        {
            Id = Guid.NewGuid(),
            RestaurantId = CatalogSeedData.BruxellesRestaurantId,
            ProductId = CatalogSeedData.VeggieBurgerId,
            Price = 0m,
            IsAvailable = true,
        });

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.CheckViolation, Assert.IsType<PostgresException>(error.InnerException).SqlState);
    }

    [Fact]
    public async Task Database_refuses_the_same_product_twice_on_a_menu()
    {
        await using var db = factory.NewDbContext();
        db.MenuItems.Add(new MenuItem
        {
            Id = Guid.NewGuid(),
            RestaurantId = CatalogSeedData.LilleRestaurantId,
            ProductId = CatalogSeedData.ClassicBurgerId,
            Price = 9.90m,
            IsAvailable = true,
        });

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(error.InnerException).SqlState);
    }

    [Fact]
    public async Task Database_refuses_to_delete_a_product_that_is_still_on_a_menu()
    {
        await using var db = factory.NewDbContext();

        var error = await Assert.ThrowsAsync<PostgresException>(() =>
            db.Products.Where(p => p.Id == CatalogSeedData.FriesId).ExecuteDeleteAsync());
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, error.SqlState);
    }

    [Fact]
    public async Task Api_reads_the_menu_from_postgres_with_exact_prices()
    {
        var menu = await factory.CreateClientWithRoles("CUSTOMER")
            .GetFromJsonAsync<List<MenuItemResponse>>($"/restaurants/{CatalogSeedData.LilleRestaurantId}/menu");

        Assert.NotNull(menu);
        Assert.Equal(6, menu.Count);
        Assert.Equal(11.90m, menu.Single(m => m.ProductId == CatalogSeedData.ClassicBurgerId).Price);
        Assert.Equal(3.90m, menu.Single(m => m.ProductId == CatalogSeedData.FriesId).Price);
        Assert.False(menu.Single(m => m.ProductId == CatalogSeedData.CaesarSaladId).IsAvailable);

        // Tri par rubrique puis par nom, fait par PostgreSQL.
        Assert.Equal(menu.OrderBy(m => m.Category, StringComparer.Ordinal).ThenBy(m => m.Name, StringComparer.Ordinal).Select(m => m.Id),
            menu.Select(m => m.Id));
    }

    [Fact]
    public async Task Api_returns_a_404_problem_for_an_unknown_restaurant()
    {
        var response = await factory.CreateClientWithRoles("CUSTOMER").GetAsync($"/restaurants/{Guid.NewGuid()}/menu");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Service_is_ready_when_its_database_answers()
    {
        var response = await factory.CreateClient().GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}

/// <summary>Un service dont la base est coupée doit passer « non prêt » sans tomber (risque OBS-2).</summary>
[Trait("Category", "Integration")]
public class PostgresUnavailableTests(PostgresCatalogApiFactory factory) : IClassFixture<PostgresCatalogApiFactory>
{
    [Fact]
    public async Task Service_stays_alive_but_not_ready_when_its_database_stops()
    {
        var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready")).StatusCode);

        await factory.StopDatabaseAsync();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/health/ready")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live")).StatusCode);
    }
}
