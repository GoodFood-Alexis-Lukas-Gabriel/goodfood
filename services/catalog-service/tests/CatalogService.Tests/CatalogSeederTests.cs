using CatalogService.Data;
using Microsoft.EntityFrameworkCore;

namespace CatalogService.Tests;

/// <summary>
/// Vérifie le comportement du seed sur une base en mémoire : il ne teste ni les
/// migrations ni les contraintes PostgreSQL (clés étrangères, CHECK), qui
/// relèvent des tests d'intégration API/PostgreSQL (GF-36).
/// </summary>
public class CatalogSeederTests
{
    private static CatalogDbContext NewContext() =>
        new(new DbContextOptionsBuilder<CatalogDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    [Fact]
    public void Seed_on_empty_database_inserts_the_whole_demo_catalog()
    {
        using var db = NewContext();

        CatalogSeeder.Seed(db);

        Assert.Equal(CatalogSeedData.Restaurants().Count, db.Restaurants.Count());
        Assert.Equal(CatalogSeedData.Products().Count, db.Products.Count());
        Assert.Equal(CatalogSeedData.MenuItems().Count, db.MenuItems.Count());
    }

    [Fact]
    public void Seed_run_twice_does_not_duplicate_rows()
    {
        using var db = NewContext();

        CatalogSeeder.Seed(db);
        CatalogSeeder.Seed(db);

        Assert.Equal(CatalogSeedData.Restaurants().Count, db.Restaurants.Count());
        Assert.Equal(CatalogSeedData.Products().Count, db.Products.Count());
        Assert.Equal(CatalogSeedData.MenuItems().Count, db.MenuItems.Count());
    }

    [Fact]
    public async Task SeedAsync_after_Seed_does_not_duplicate_rows()
    {
        await using var db = NewContext();

        CatalogSeeder.Seed(db);
        await CatalogSeeder.SeedAsync(db);

        Assert.Equal(CatalogSeedData.MenuItems().Count, await db.MenuItems.CountAsync());
    }

    [Fact]
    public void Seed_adds_back_missing_rows_and_keeps_existing_ones_unchanged()
    {
        using var db = NewContext();
        CatalogSeeder.Seed(db);

        var removed = db.MenuItems.OrderBy(m => m.Id).First();
        var edited = db.MenuItems.OrderBy(m => m.Id).Skip(1).First();
        db.MenuItems.Remove(removed);
        edited.Price = 99.99m;
        db.SaveChanges();
        db.ChangeTracker.Clear();

        CatalogSeeder.Seed(db);

        Assert.NotNull(db.MenuItems.Find(removed.Id));
        Assert.Equal(99.99m, db.MenuItems.Find(edited.Id)!.Price);
    }
}
