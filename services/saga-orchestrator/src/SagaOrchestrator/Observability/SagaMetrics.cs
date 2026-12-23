using System.Diagnostics.Metrics;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using SagaOrchestrator.Domain;

namespace SagaOrchestrator.Observability;

/// <summary>
/// Métriques au format Prometheus, avec OpenTelemetry, comme Catalog et Order (décision D-15) :
/// servies sur un port de gestion à part (8081 par défaut). En plus des compteurs HTTP et runtime
/// de .NET, la Saga compte ses transitions, ses nouveaux essais et ses messages : un pic
/// d'annulations ou d'interventions manuelles se voit dans Grafana.
/// </summary>
public sealed class SagaMetrics : IDisposable
{
    public const string ServiceName = "saga-orchestrator";
    public const string MeterName = "GoodFood.SagaOrchestrator";
    public const string Path = "/metrics";
    public const int DefaultPort = 8081;

    // Requêtes HTTP (sondes), connexions Kestrel, runtime (mémoire, GC, threads), et les compteurs de la Saga.
    public static readonly string[] Meters =
    [
        "Microsoft.AspNetCore.Hosting",
        "Microsoft.AspNetCore.Server.Kestrel",
        "System.Runtime",
        MeterName,
    ];

    private readonly Meter _meter;
    private readonly Counter<long> _transitions;
    private readonly Counter<long> _retries;
    private readonly Counter<long> _messagesPublished;
    private readonly Counter<long> _messagesHandled;

    public SagaMetrics(IMeterFactory meters)
    {
        _meter = meters.Create(MeterName);
        _transitions = _meter.CreateCounter<long>("goodfood.saga.transitions", unit: "{transition}", description: "Sagas arrivées dans un état, par état d'arrivée");
        _retries = _meter.CreateCounter<long>("goodfood.saga.retries", unit: "{command}", description: "Commandes renvoyées après un délai dépassé, par état de la Saga");
        _messagesPublished = _meter.CreateCounter<long>("goodfood.messages.published", unit: "{message}", description: "Messages publiés sur RabbitMQ (outbox)");
        _messagesHandled = _meter.CreateCounter<long>("goodfood.messages.handled", unit: "{message}", description: "Messages reçus, par type et par issue");
    }

    /// <summary>Un pas de la Saga, venu d'un événement ou d'un délai dépassé. Un pas ignoré ne compte pas.</summary>
    public void StepTaken(SagaStep step)
    {
        switch (step.Outcome)
        {
            case StepOutcome.Moved:
                _transitions.Add(1, new KeyValuePair<string, object?>("state", SagaStateCodes.ToCode(step.To)));
                break;
            case StepOutcome.Retried:
                _retries.Add(1, new KeyValuePair<string, object?>("state", SagaStateCodes.ToCode(step.To)));
                break;
        }
    }

    public void MessagePublished(string eventType) => _messagesPublished.Add(1, new KeyValuePair<string, object?>("event_type", eventType));

    /// <summary>Issue : applied, already_done, retried, dead_lettered (mêmes valeurs qu'Order).</summary>
    public void MessageHandled(string eventType, string outcome) =>
        _messagesHandled.Add(1, new("event_type", eventType), new("outcome", outcome));

    public static int Port(IConfiguration configuration) => configuration.GetValue("Metrics:Port", DefaultPort);

    public void Dispose() => _meter.Dispose();
}

public static class SagaMetricsRegistration
{
    public static IServiceCollection AddSagaMetrics(this IServiceCollection services)
    {
        services.AddSingleton<SagaMetrics>();
        services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(SagaMetrics.ServiceName))
            .WithMetrics(metrics => metrics
                .AddMeter(SagaMetrics.Meters)
                .AddPrometheusExporter());

        return services;
    }

    /// <summary>
    /// Sert /metrics seulement aux connexions arrivées sur le port de gestion. Le contrôle porte
    /// sur le port local de la connexion, que le client ne peut pas falsifier (contrairement à l'en-tête Host).
    /// </summary>
    public static IApplicationBuilder UseSagaMetricsEndpoint(this IApplicationBuilder app, int port) =>
        app.UseOpenTelemetryPrometheusScrapingEndpoint(
            context => context.Request.Path == SagaMetrics.Path && context.Connection.LocalPort == port);
}
