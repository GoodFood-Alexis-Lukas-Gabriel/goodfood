using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Npgsql;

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
            .UseNpgsql(WithoutKerberos(connectionString))
            .UseSnakeCaseNamingConvention()
            // Le seed passe après chaque migration, même s'il n'y a rien à migrer.
            .UseSeeding((context, _) => CatalogSeeder.Seed(context))
            .UseAsyncSeeding((context, _, cancellationToken) => CatalogSeeder.SeedAsync(context, cancellationToken));

    /// <summary>
    /// Depuis Npgsql 10, le client tente d'abord un chiffrement Kerberos (GSS). L'image
    /// « chiseled » n'a pas la bibliothèque Kerberos : la tentative échoue et écrit une erreur
    /// dans les logs, puis Npgsql se connecte normalement. Le POC s'authentifie par mot de
    /// passe, sans Kerberos : on désactive la tentative pour garder des logs sans fausse erreur.
    /// </summary>
    public static string WithoutKerberos(string connectionString) =>
        new NpgsqlConnectionStringBuilder(connectionString) { GssEncryptionMode = GssEncryptionMode.Disable }.ConnectionString;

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
