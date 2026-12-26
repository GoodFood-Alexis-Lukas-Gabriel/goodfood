using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using SagaOrchestrator.Data;
using SagaOrchestrator.Domain;
using SagaOrchestrator.Messaging;
using SagaOrchestrator.Observability;

var builder = WebApplication.CreateBuilder(args);
var migrateOnly = args.Contains("migrate");

builder.Services.AddSagaDatabase(builder.Configuration);
builder.Services.AddOptions<SagaTimeouts>()
    .Bind(builder.Configuration.GetSection(SagaTimeouts.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

if (!migrateOnly)
{
    // La commande « migrate » n'a pas besoin de RabbitMQ, ni du relevé des délais.
    builder.Services.AddSagaMessaging(builder.Configuration);
}

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSagaMetrics();
builder.Services.AddHealthChecks()
    .AddDbContextCheck<SagaDbContext>(tags: ["ready"]);

var app = builder.Build();

// « dotnet run -- migrate » : applique les migrations et s'arrête. Les migrations ne sont
// pas lancées au démarrage du service : avec plusieurs pods, chaque réplique migrerait.
if (migrateOnly)
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<SagaDbContext>();
    await db.Database.MigrateAsync();
    app.Logger.LogInformation("Base de la Saga à jour : {Sagas} sagas", await db.Sagas.CountAsync());
    return;
}

// La Saga n'a pas d'API : elle écoute RabbitMQ. Seules les sondes de santé (port 8080) et les
// métriques (port de gestion, 8081) sont exposées, sans jeton, à Kubernetes et à Prometheus.
// « live » dit que le processus répond, « ready » qu'il joint sa base. « ready » ne dépend pas
// de RabbitMQ : sans lui, les commandes attendent dans l'outbox.
app.UseSagaMetricsEndpoint(SagaMetrics.Port(app.Configuration));
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains("ready") });

app.Run();

// Rend la classe Program visible des tests d'intégration.
public partial class Program;
