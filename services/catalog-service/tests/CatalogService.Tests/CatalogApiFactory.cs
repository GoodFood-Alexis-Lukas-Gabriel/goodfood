using System.Security.Claims;
using System.Text;
using System.Text.Json;
using CatalogService.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace CatalogService.Tests;

/// <summary>
/// Démarre l'API en mémoire pour les tests. Keycloak est remplacé par une clé de signature
/// de test ; la validation des jetons (signature, émetteur, expiration, rôles) reste celle
/// du service. Chaque fabrique dérivée choisit sa base de données.
/// </summary>
public abstract class CatalogApiFactoryBase : WebApplicationFactory<Program>
{
    public const string Issuer = "https://keycloak.test/realms/goodfood";

    private static readonly SymmetricSecurityKey SigningKey =
        new(Encoding.UTF8.GetBytes("cle-de-test-uniquement-pour-les-tests-du-catalogue"));

    /// <summary>Chaîne de connexion donnée au service.</summary>
    protected abstract string ConnectionString { get; }

    /// <summary>Permet de remplacer la base configurée par le service.</summary>
    protected virtual void ConfigureDatabase(IServiceCollection services)
    {
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Catalog", ConnectionString);
        builder.UseSetting("Auth:Authority", Issuer);

        builder.ConfigureTestServices(services =>
        {
            ConfigureDatabase(services);

            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                var configuration = new OpenIdConnectConfiguration { Issuer = Issuer };
                configuration.SigningKeys.Add(SigningKey);
                options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
            });

            services.AddSingleton<IStartupFilter, LocalPortFromHostHeader>();
        });
    }

    /// <summary>Client qui joint le port de gestion (métriques), comme le ferait Prometheus.</summary>
    public HttpClient CreateManagementClient(int port) =>
        CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri($"http://localhost:{port}") });

    public HttpClient CreateClientWithRoles(params string[] roles) => CreateClientWithToken(CreateToken(roles));

    public HttpClient CreateClientWithToken(string token)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        return client;
    }

    /// <summary>Jeton au format Keycloak : rôles du realm dans « realm_access.roles ».</summary>
    public static string CreateToken(
        string[] roles,
        DateTime? expires = null,
        string issuer = Issuer,
        SecurityKey? signingKey = null)
    {
        var expiry = expires ?? DateTime.UtcNow.AddMinutes(5);
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = issuer,
            NotBefore = expiry.AddMinutes(-10),
            IssuedAt = expiry.AddMinutes(-10),
            Expires = expiry,
            Subject = new ClaimsIdentity([new Claim("preferred_username", "demo-client")]),
            Claims = new Dictionary<string, object>
            {
                ["realm_access"] = JsonSerializer.SerializeToElement(new { roles }),
            },
            SigningCredentials = new SigningCredentials(signingKey ?? SigningKey, SecurityAlgorithms.HmacSha256),
        };
        return new JsonWebTokenHandler().CreateToken(descriptor);
    }

    /// <summary>
    /// Le serveur de test n'ouvre pas de vrai port : la connexion n'a pas de port local.
    /// On le reprend de l'en-tête Host pour simuler les deux ports de Kestrel (API et gestion).
    /// </summary>
    private sealed class LocalPortFromHostHeader : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((HttpContext context, RequestDelegate nextMiddleware) =>
            {
                context.Connection.LocalPort = context.Request.Host.Port ?? 80;
                return nextMiddleware(context);
            });
            next(app);
        };
    }
}

/// <summary>Fabrique rapide, sans Docker : base en mémoire chargée avec le seed.</summary>
public class CatalogApiFactory : CatalogApiFactoryBase
{
    private readonly string _databaseName = Guid.NewGuid().ToString();

    // Valeur factice : la base configurée par le service est remplacée ci-dessous.
    protected override string ConnectionString => "Host=unused";

    protected override void ConfigureDatabase(IServiceCollection services)
    {
        services.RemoveAll<DbContextOptions<CatalogDbContext>>();
        services.RemoveAll<IDbContextOptionsConfiguration<CatalogDbContext>>();
        services.AddDbContext<CatalogDbContext>(options => options.UseInMemoryDatabase(_databaseName));
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);
        using var scope = host.Services.CreateScope();
        CatalogSeeder.Seed(scope.ServiceProvider.GetRequiredService<CatalogDbContext>());
        return host;
    }
}
