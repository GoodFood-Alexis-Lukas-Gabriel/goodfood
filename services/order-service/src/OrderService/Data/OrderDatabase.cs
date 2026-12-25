using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Npgsql;

namespace OrderService.Data;

/// <summary>
/// Configuration unique de la base des commandes, partagée par l'application
/// et par l'outil « dotnet ef » (fabrique de conception ci-dessous).
/// </summary>
public static class OrderDatabase
{
    /// <summary>Nom de la chaîne de connexion : « ConnectionStrings:Orders », ou la variable d'environnement ConnectionStrings__Orders.</summary>
    public const string ConnectionStringName = "Orders";

    public static void Configure(DbContextOptionsBuilder options, string connectionString) =>
        options
            .UseNpgsql(WithoutKerberos(connectionString))
            .UseSnakeCaseNamingConvention();

    /// <summary>
    /// Depuis Npgsql 10, le client tente d'abord un chiffrement Kerberos (GSS) ; sans la
    /// bibliothèque Kerberos (image « chiseled »), il écrit une fausse erreur dans les logs.
    /// Le POC s'authentifie par mot de passe : on désactive la tentative (comme Catalog).
    /// </summary>
    public static string WithoutKerberos(string connectionString) =>
        new NpgsqlConnectionStringBuilder(connectionString) { GssEncryptionMode = GssEncryptionMode.Disable }.ConnectionString;

    public static IServiceCollection AddOrderDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException(
                $"Chaîne de connexion « {ConnectionStringName} » absente : définir la variable d'environnement " +
                $"ConnectionStrings__{ConnectionStringName} (voir env.example).");

        return services.AddDbContext<OrderDbContext>(options => Configure(options, connectionString));
    }
}

/// <summary>
/// Utilisée seulement par « dotnet ef migrations add » : la génération d'une
/// migration ne se connecte pas à la base, la chaîne ci-dessous n'est jamais ouverte.
/// </summary>
public class OrderDbContextDesignTimeFactory : IDesignTimeDbContextFactory<OrderDbContext>
{
    public OrderDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<OrderDbContext>();
        OrderDatabase.Configure(options, "Host=localhost;Database=orders_design_time");
        return new OrderDbContext(options.Options);
    }
}
