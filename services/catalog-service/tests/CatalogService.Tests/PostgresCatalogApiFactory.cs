using CatalogService.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace CatalogService.Tests;

/// <summary>
/// API branchée sur un vrai PostgreSQL, lancé dans un conteneur jetable (Testcontainers, Docker requis).
/// Le schéma et les données viennent des vraies migrations et du vrai seed, comme en déploiement.
/// </summary>
public class PostgresCatalogApiFactory : CatalogApiFactoryBase, IAsyncLifetime
{
    // Même version majeure que celle à déployer dans Minikube (à aligner avec GF-72).
    public const string PostgresImage = "postgres:17-alpine";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder(PostgresImage).Build();

    protected override string ConnectionString => _postgres.GetConnectionString();

    public virtual async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await MigrateAsync();
    }

    /// <summary>Applique les migrations puis le seed, comme la commande « migrate » du service.</summary>
    public async Task MigrateAsync()
    {
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Database.MigrateAsync();
    }

    /// <summary>Contexte neuf pour lire ou écrire directement dans la base du test.</summary>
    public CatalogDbContext NewDbContext()
    {
        var options = new DbContextOptionsBuilder<CatalogDbContext>();
        CatalogDatabase.Configure(options, ConnectionString);
        return new CatalogDbContext(options.Options);
    }

    /// <summary>Arrête PostgreSQL, pour tester le comportement du service sans sa base.</summary>
    public Task StopDatabaseAsync() => _postgres.StopAsync();

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await DisposeContainersAsync();
    }

    /// <summary>Supprime les conteneurs du test, une fois l'API arrêtée.</summary>
    protected virtual async Task DisposeContainersAsync() => await _postgres.DisposeAsync();
}
