using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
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
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using OrderService.Catalog;
using OrderService.Data;

namespace OrderService.Tests;

/// <summary>
/// Démarre l'API en mémoire pour les tests. Keycloak est remplacé par une clé de signature
/// de test, et Catalog par <see cref="FakeCatalog"/>. La validation des jetons et les règles
/// d'accès restent celles du service. Chaque fabrique dérivée choisit sa base de données.
/// </summary>
public abstract class OrderApiFactoryBase : WebApplicationFactory<Program>
{
    public const string Issuer = "https://keycloak.test/realms/goodfood";

    public const string Alice = "6f1c2a9e-0b7d-4c55-9a51-3d2f8e7b1c40";

    public const string Bob = "9a2d4e6f-1c3b-4a5d-8e7f-0b1c2d3e4f50";

    private static readonly SymmetricSecurityKey SigningKey =
        new(Encoding.UTF8.GetBytes("cle-de-test-uniquement-pour-les-tests-des-commandes"));

    public FakeCatalog Catalog { get; } = new();

    public TestClock Clock { get; } = new();

    protected abstract string ConnectionString { get; }

    /// <summary>Faux par défaut : les tests de l'API vérifient l'outbox sans broker.</summary>
    protected virtual bool RabbitMqEnabled => false;

    protected virtual string? RabbitMqUri => null;

    protected virtual void ConfigureDatabase(IServiceCollection services)
    {
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Orders", ConnectionString);
        builder.UseSetting("Auth:Authority", Issuer);
        builder.UseSetting("Catalog:BaseUrl", "http://catalog.test/");
        builder.UseSetting("RabbitMq:Enabled", RabbitMqEnabled ? "true" : "false");
        builder.UseSetting("RabbitMq:Uri", RabbitMqUri);

        builder.ConfigureTestServices(services =>
        {
            ConfigureDatabase(services);

            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                var configuration = new OpenIdConnectConfiguration { Issuer = Issuer };
                configuration.SigningKeys.Add(SigningKey);
                options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
            });

            services.AddHttpClient<CatalogClient>().ConfigurePrimaryHttpMessageHandler(() => Catalog);
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            services.AddSingleton<IStartupFilter, LocalPortFromHostHeader>();
        });
    }

    /// <summary>Client qui joint le port de gestion (métriques), comme le ferait Prometheus.</summary>
    public HttpClient CreateManagementClient(int port) =>
        CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri($"http://localhost:{port}") });

    public HttpClient CreateClientFor(string? subject, params string[] roles) => CreateClientWithToken(CreateToken(subject, roles));

    public HttpClient CreateClientWithToken(string token)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        return client;
    }

    /// <summary>Jeton au format Keycloak : identifiant dans « sub », rôles dans « realm_access.roles ».</summary>
    public static string CreateToken(string? subject, string[] roles)
    {
        var claims = new List<Claim> { new("preferred_username", "demo") };
        if (subject is not null)
        {
            claims.Add(new Claim("sub", subject));
        }

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Expires = DateTime.UtcNow.AddMinutes(5),
            Subject = new ClaimsIdentity(claims),
            Claims = new Dictionary<string, object> { ["realm_access"] = JsonSerializer.SerializeToElement(new { roles }) },
            SigningCredentials = new SigningCredentials(SigningKey, SecurityAlgorithms.HmacSha256),
        });
    }
}

/// <summary>
/// Le serveur de test n'ouvre pas de vrai port : la connexion n'a pas de port local.
/// On le reprend de l'en-tête Host pour simuler les deux ports de Kestrel (API et gestion).
/// </summary>
public sealed class LocalPortFromHostHeader : IStartupFilter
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

/// <summary>Horloge de test : chaque lecture avance d'une minute, pour que deux commandes ne soient jamais simultanées.</summary>
public class TestClock : TimeProvider
{
    private DateTimeOffset _now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => _now = _now.AddMinutes(1);
}

/// <summary>Fabrique rapide, sans Docker : base en mémoire, propre à chaque fabrique.</summary>
public class OrderApiFactory : OrderApiFactoryBase
{
    private readonly string _databaseName = Guid.NewGuid().ToString();

    protected override string ConnectionString => "Host=unused";

    protected override void ConfigureDatabase(IServiceCollection services)
    {
        services.RemoveAll<DbContextOptions<OrderDbContext>>();
        services.RemoveAll<IDbContextOptionsConfiguration<OrderDbContext>>();
        services.AddDbContext<OrderDbContext>(options => options.UseInMemoryDatabase(_databaseName));
    }

    public OrderDbContext NewDbContext() => Services.CreateScope().ServiceProvider.GetRequiredService<OrderDbContext>();
}

/// <summary>
/// Faux Catalog Service : répond à GET /restaurants/{id} et GET /restaurants/{id}/menu avec les
/// données de démonstration, au format du contrat de Catalog, et garde les requêtes reçues.
/// </summary>
public class FakeCatalog : HttpMessageHandler
{
    public static readonly Guid Lille = Guid.Parse("0b6f4a1e-6d0a-4c39-9b1e-2f6f7d1d2a01");
    public static readonly Guid Bruxelles = Guid.Parse("0b6f4a1e-6d0a-4c39-9b1e-2f6f7d1d2a02");

    public static readonly Guid LilleBurger = Guid.Parse("5a000000-0000-4000-8000-000000000001");
    public static readonly Guid LilleFries = Guid.Parse("5a000000-0000-4000-8000-000000000002");
    public static readonly Guid LilleSaladUnavailable = Guid.Parse("5a000000-0000-4000-8000-000000000003");
    public static readonly Guid BruxellesBurger = Guid.Parse("5a000000-0000-4000-8000-000000000004");

    private readonly Dictionary<Guid, object[]> _menus = new()
    {
        [Lille] =
        [
            MenuItem(LilleBurger, "Burger classique", 11.90m, true),
            MenuItem(LilleFries, "Frites", 3.50m, true),
            MenuItem(LilleSaladUnavailable, "Salade César", 9.50m, false),
        ],
        [Bruxelles] = [MenuItem(BruxellesBurger, "Burger classique", 12.50m, true)],
    };

    // Format du contrat de Catalog (RestaurantResponse).
    private readonly Dictionary<Guid, object> _restaurants = new()
    {
        [Lille] = new { id = Lille, name = "GoodFood Lille Centre", address = "12 rue Faidherbe", city = "Lille" },
        [Bruxelles] = new { id = Bruxelles, name = "GoodFood Bruxelles Louise", address = "45 avenue Louise", city = "Bruxelles" },
    };

    public ConcurrentQueue<HttpRequestMessage> Requests { get; } = new();

    /// <summary>Simule une panne : null = normal, sinon le statut renvoyé (0 = connexion impossible).</summary>
    public HttpStatusCode? Failure { get; set; }

    // Format du contrat de Catalog (MenuItemResponse), champs inutiles à Order compris.
    private static object MenuItem(Guid id, string name, decimal price, bool available) => new
    {
        id,
        productId = Guid.NewGuid(),
        name,
        description = (string?)null,
        category = "Plats",
        price,
        isAvailable = available,
    };

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Enqueue(request);

        if (Failure == 0)
        {
            throw new HttpRequestException("Connexion refusée (simulée).");
        }

        if (Failure is { } status)
        {
            return Task.FromResult(new HttpResponseMessage(status));
        }

        var segments = request.RequestUri!.AbsolutePath.Trim('/').Split('/');
        if (request.Method == HttpMethod.Get && segments is ["restaurants", var id, "menu"]
            && Guid.TryParse(id, out var restaurantId) && _menus.TryGetValue(restaurantId, out var menu))
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(menu) });
        }

        if (request.Method == HttpMethod.Get && segments is ["restaurants", var restaurantPath]
            && Guid.TryParse(restaurantPath, out var knownId) && _restaurants.TryGetValue(knownId, out var restaurant))
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(restaurant) });
        }

        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
    }
}
