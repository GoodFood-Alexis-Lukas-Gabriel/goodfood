using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using OrderService.Api;
using OrderService.Auth;
using OrderService.Catalog;
using OrderService.Data;
using OrderService.Messaging;
using OrderService.Observability;

var builder = WebApplication.CreateBuilder(args);
var migrateOnly = args.Contains("migrate");

// Erreurs HTTP homogènes : toute réponse d'erreur sans corps devient un application/problem+json (RFC 9457).
builder.Services.AddProblemDetails();
// Un nombre reste un nombre JSON : pas de « "2" » accepté en texte, et le contrat OpenAPI déclare « number ».
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict);
// Un corps illisible donne 400 dans tous les environnements. En Development, ASP.NET Core lève
// sinon une exception, que le gestionnaire d'erreurs transforme en 500.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
builder.Services.AddOpenApi(OpenApiSecurity.Configure);
builder.Services.AddOrderDatabase(builder.Configuration);
if (!migrateOnly)
{
    // La commande « migrate » ne sert aucune requête : elle n'a besoin ni de Keycloak, ni de Catalog, ni de RabbitMQ.
    builder.Services.AddOrderAuth(builder.Configuration);
    builder.Services.AddCatalogClient(builder.Configuration);
    builder.Services.AddOrderMessaging(builder.Configuration);
}

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<OrderPlacement>();
builder.Services.AddOrderMetrics();
builder.Services.AddHealthChecks()
    .AddDbContextCheck<OrderDbContext>(tags: ["ready"]);

var app = builder.Build();

// « dotnet run -- migrate » : applique les migrations et s'arrête. Les migrations ne sont
// pas lancées au démarrage du service : avec plusieurs pods (HPA), chaque réplique migrerait.
if (migrateOnly)
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<OrderDbContext>();
    await db.Database.MigrateAsync();
    app.Logger.LogInformation("Base des commandes à jour : {Orders} commandes", await db.Orders.CountAsync());
    return;
}

app.UseExceptionHandler();
// Avant l'authentification : Prometheus lit /metrics sans jeton, sur le port de gestion seulement.
app.UseOrderMetricsEndpoint(OrderMetrics.Port(app.Configuration));
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapOrderEndpoints();

// Santé, sans jeton : « live » dit que le processus répond, « ready » qu'il joint sa base.
// « ready » ne dépend pas de Catalog : sans lui, la lecture des commandes fonctionne encore.
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains("ready") }).AllowAnonymous();

app.Run();

// Rend la classe Program visible des tests d'intégration (WebApplicationFactory).
public partial class Program;
