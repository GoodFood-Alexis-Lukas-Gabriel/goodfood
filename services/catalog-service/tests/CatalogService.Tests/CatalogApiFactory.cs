using System.Security.Claims;
using System.Text;
using System.Text.Json;
using CatalogService.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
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
/// Démarre l'API en mémoire pour les tests. Deux dépendances externes sont remplacées :
/// PostgreSQL par une base en mémoire chargée avec le seed, et Keycloak par une clé
/// de signature de test. La validation des jetons (signature, émetteur, expiration,
/// rôles) reste celle du service.
/// </summary>
public class CatalogApiFactory : WebApplicationFactory<Program>
{
    public const string Issuer = "https://keycloak.test/realms/goodfood";

    private static readonly SymmetricSecurityKey SigningKey =
        new(Encoding.UTF8.GetBytes("cle-de-test-uniquement-pour-les-tests-du-catalogue"));

    private readonly string _databaseName = Guid.NewGuid().ToString();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Valeurs factices : la base est remplacée et aucun appel n'est fait à Keycloak.
        builder.UseSetting("ConnectionStrings:Catalog", "Host=unused");
        builder.UseSetting("Auth:Authority", Issuer);

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<CatalogDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<CatalogDbContext>>();
            services.AddDbContext<CatalogDbContext>(options => options.UseInMemoryDatabase(_databaseName));

            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                var configuration = new OpenIdConnectConfiguration { Issuer = Issuer };
                configuration.SigningKeys.Add(SigningKey);
                options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
            });
        });
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);
        using var scope = host.Services.CreateScope();
        CatalogSeeder.Seed(scope.ServiceProvider.GetRequiredService<CatalogDbContext>());
        return host;
    }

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
}
