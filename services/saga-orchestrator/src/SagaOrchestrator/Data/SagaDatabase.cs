using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Npgsql;

namespace SagaOrchestrator.Data;

/// <summary>
/// Configuration unique de la base de la Saga, partagée par l'application et par l'outil
/// « dotnet ef » (fabrique de conception ci-dessous). Même forme qu'Order Service.
/// </summary>
public static class SagaDatabase
{
    /// <summary>Nom de la chaîne de connexion : « ConnectionStrings:Sagas », ou la variable d'environnement ConnectionStrings__Sagas.</summary>
    public const string ConnectionStringName = "Sagas";

    public static void Configure(DbContextOptionsBuilder options, string connectionString) =>
        options
            .UseNpgsql(WithoutKerberos(connectionString))
            .UseSnakeCaseNamingConvention();

    /// <summary>
    /// Depuis Npgsql 10, le client tente d'abord un chiffrement Kerberos (GSS) ; sans la
    /// bibliothèque Kerberos (image « chiseled »), il écrit une fausse erreur dans les logs.
    /// Le POC s'authentifie par mot de passe : on désactive la tentative (comme Catalog et Order).
    /// </summary>
    public static string WithoutKerberos(string connectionString) =>
        new NpgsqlConnectionStringBuilder(connectionString) { GssEncryptionMode = GssEncryptionMode.Disable }.ConnectionString;

    public static IServiceCollection AddSagaDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException(
                $"Chaîne de connexion « {ConnectionStringName} » absente : définir la variable d'environnement " +
                $"ConnectionStrings__{ConnectionStringName} (voir env.example).");

        return services.AddDbContext<SagaDbContext>(options => Configure(options, connectionString));
    }
}

/// <summary>
/// Utilisée seulement par « dotnet ef migrations add » : la génération d'une
/// migration ne se connecte pas à la base, la chaîne ci-dessous n'est jamais ouverte.
/// </summary>
public class SagaDbContextDesignTimeFactory : IDesignTimeDbContextFactory<SagaDbContext>
{
    public SagaDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<SagaDbContext>();
        SagaDatabase.Configure(options, "Host=localhost;Database=sagas_design_time");
        return new SagaDbContext(options.Options);
    }
}
