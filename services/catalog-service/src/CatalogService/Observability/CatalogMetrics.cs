using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;

namespace CatalogService.Observability;

/// <summary>
/// Métriques au format Prometheus, avec OpenTelemetry (décision D-15 du livret Scrum).
/// Elles sont servies sur un port de gestion à part (8081 par défaut), pas sur le port de
/// l'API : la gateway publie le port de l'API sous /catalog/**, et /metrics ne doit pas
/// être joignable de l'extérieur. Prometheus les lit directement sur le pod.
/// </summary>
public static class CatalogMetrics
{
    public const string ServiceName = "catalog-service";
    public const string Path = "/metrics";
    public const int DefaultPort = 8081;

    // Compteurs déjà publiés par .NET et ASP.NET Core : requêtes HTTP (durée, code de réponse,
    // route), connexions Kestrel, et runtime (mémoire, GC, threads).
    private static readonly string[] Meters =
    [
        "Microsoft.AspNetCore.Hosting",
        "Microsoft.AspNetCore.Server.Kestrel",
        "System.Runtime",
    ];

    public static int Port(IConfiguration configuration) => configuration.GetValue("Metrics:Port", DefaultPort);

    public static IServiceCollection AddCatalogMetrics(this IServiceCollection services)
    {
        services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(ServiceName))
            .WithMetrics(metrics => metrics
                .AddMeter(Meters)
                .AddPrometheusExporter());

        return services;
    }

    /// <summary>
    /// Sert /metrics seulement aux connexions arrivées sur le port de gestion. Le contrôle porte
    /// sur le port local de la connexion, que le client ne peut pas falsifier (contrairement à l'en-tête Host).
    /// </summary>
    public static IApplicationBuilder UseCatalogMetricsEndpoint(this IApplicationBuilder app, int port) =>
        app.UseOpenTelemetryPrometheusScrapingEndpoint(
            context => context.Request.Path == Path && context.Connection.LocalPort == port);
}
