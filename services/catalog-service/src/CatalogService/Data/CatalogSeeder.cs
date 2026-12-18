using CatalogService.Domain;
using Microsoft.EntityFrameworkCore;

namespace CatalogService.Data;

/// <summary>
/// Insère le jeu de démonstration de <see cref="CatalogSeedData"/>.
/// Idempotent : une ligne déjà présente (même identifiant) n'est ni dupliquée
/// ni écrasée ; seules les lignes manquantes sont ajoutées.
/// EF Core l'appelle après chaque migration (voir <see cref="CatalogDatabase"/>).
/// </summary>
public static class CatalogSeeder
{
    // Version synchrone : utilisée par « dotnet ef database update » et les bundles de migration.
    public static void Seed(DbContext context)
    {
        AddMissing(context, CatalogSeedData.Restaurants(), r => r.Id);
        AddMissing(context, CatalogSeedData.Products(), p => p.Id);
        AddMissing(context, CatalogSeedData.MenuItems(), m => m.Id);
        context.SaveChanges();
    }

    // Version asynchrone : utilisée par MigrateAsync (commande « migrate » du service).
    public static async Task SeedAsync(DbContext context, CancellationToken cancellationToken = default)
    {
        await AddMissingAsync(context, CatalogSeedData.Restaurants(), r => r.Id, cancellationToken);
        await AddMissingAsync(context, CatalogSeedData.Products(), p => p.Id, cancellationToken);
        await AddMissingAsync(context, CatalogSeedData.MenuItems(), m => m.Id, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
    }

    private static void AddMissing<T>(DbContext context, IEnumerable<T> items, Func<T, Guid> id) where T : class
    {
        foreach (var item in items)
        {
            if (context.Find<T>(id(item)) is null)
            {
                context.Add(item);
            }
        }
    }

    private static async Task AddMissingAsync<T>(
        DbContext context, IEnumerable<T> items, Func<T, Guid> id, CancellationToken cancellationToken) where T : class
    {
        foreach (var item in items)
        {
            if (await context.FindAsync<T>([id(item)], cancellationToken) is null)
            {
                context.Add(item);
            }
        }
    }
}
