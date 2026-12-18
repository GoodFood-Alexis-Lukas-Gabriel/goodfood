using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CatalogService.Data;

/// <summary>
/// Configuration unique de la base du catalogue, partagée par l'application
/// et par l'outil « dotnet ef » (fabrique de conception ci-dessous).
/// </summary>
public static class CatalogDatabase
{
    /// <summary>Nom de la chaîne de connexion : « ConnectionStrings:Catalog », ou la variable d'environnement ConnectionStrings__Catalog.</summary>
    public const string ConnectionStringName = "Catalog";

    public static void Configure(DbContextOptionsBuilder options, string connectionString) =>
        options
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention()
            // Le seed passe après chaque migration, même s'il n'y a rien à migrer.
            .UseSeeding((context, _) => CatalogSeeder.Seed(context))
            .UseAsyncSeeding((context, _, cancellationToken) => CatalogSeeder.SeedAsync(context, cancellationToken));

    public static IServiceCollection AddCatalogDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException(
                $"Chaîne de connexion « {ConnectionStringName} » absente : définir la variable d'environnement " +
                $"ConnectionStrings__{ConnectionStringName} (voir env.example).");

        return services.AddDbContext<CatalogDbContext>(options => Configure(options, connectionString));
    }
}

/// <summary>
/// Utilisée seulement par « dotnet ef migrations add » : la génération d'une
/// migration ne se connecte pas à la base, la chaîne ci-dessous n'est jamais ouverte.
/// Pour « dotnet ef database update », passer la vraie chaîne avec --connection.
/// </summary>
public class CatalogDbContextDesignTimeFactory : IDesignTimeDbContextFactory<CatalogDbContext>
{
    public CatalogDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<CatalogDbContext>();
        CatalogDatabase.Configure(options, "Host=localhost;Database=catalog_design_time");
        return new CatalogDbContext(options.Options);
    }
}
