using System.Diagnostics.Metrics;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;

namespace OrderService.Observability;

/// <summary>
/// Métriques au format Prometheus, avec OpenTelemetry, comme Catalog (décision D-15) : servies
/// sur un port de gestion à part (8081 par défaut), que la gateway ne publie pas. En plus des
/// compteurs HTTP et runtime de .NET, Order compte ses commandes et ses messages.
/// </summary>
public sealed class OrderMetrics : IDisposable
{
    public const string ServiceName = "order-service";
    public const string MeterName = "GoodFood.OrderService";
    public const string Path = "/metrics";
    public const int DefaultPort = 8081;

    // Requêtes HTTP (durée, code, route), connexions Kestrel, runtime (mémoire, GC, threads), et les compteurs d'Order.
    public static readonly string[] Meters =
    [
        "Microsoft.AspNetCore.Hosting",
        "Microsoft.AspNetCore.Server.Kestrel",
        "System.Runtime",
        MeterName,
    ];

    private readonly Meter _meter;
    private readonly Counter<long> _ordersPlaced;
    private readonly Counter<long> _messagesPublished;
    private readonly Counter<long> _messagesHandled;

    public OrderMetrics(IMeterFactory meters)
    {
        _meter = meters.Create(MeterName);
        _ordersPlaced = _meter.CreateCounter<long>("goodfood.orders.placed", unit: "{order}", description: "Commandes créées");
        _messagesPublished = _meter.CreateCounter<long>("goodfood.messages.published", unit: "{message}", description: "Messages publiés sur RabbitMQ (outbox)");
        _messagesHandled = _meter.CreateCounter<long>("goodfood.messages.handled", unit: "{message}", description: "Messages reçus, par type et par issue");
    }

    public void OrderPlaced() => _ordersPlaced.Add(1);

    public void MessagePublished(string eventType) => _messagesPublished.Add(1, new KeyValuePair<string, object?>("event_type", eventType));

    /// <summary>Issue : applied, already_done, ignored (événement en retard, D-25), retried, dead_lettered.</summary>
    public void MessageHandled(string eventType, string outcome) =>
        _messagesHandled.Add(1, new("event_type", eventType), new("outcome", outcome));

    public static int Port(IConfiguration configuration) => configuration.GetValue("Metrics:Port", DefaultPort);

    public void Dispose() => _meter.Dispose();
}

public static class OrderMetricsRegistration
{
    public static IServiceCollection AddOrderMetrics(this IServiceCollection services)
    {
        services.AddSingleton<OrderMetrics>();
        services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(OrderMetrics.ServiceName))
            .WithMetrics(metrics => metrics
                .AddMeter(OrderMetrics.Meters)
                .AddPrometheusExporter());

        return services;
    }

    /// <summary>
    /// Sert /metrics seulement aux connexions arrivées sur le port de gestion. Le contrôle porte
    /// sur le port local de la connexion, que le client ne peut pas falsifier (contrairement à l'en-tête Host).
    /// </summary>
    public static IApplicationBuilder UseOrderMetricsEndpoint(this IApplicationBuilder app, int port) =>
        app.UseOpenTelemetryPrometheusScrapingEndpoint(
            context => context.Request.Path == OrderMetrics.Path && context.Connection.LocalPort == port);
}
