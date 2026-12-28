using System.Text.Json.Serialization;
using CatalogService.Api;
using CatalogService.Auth;
using CatalogService.Data;
using CatalogService.Observability;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var migrateOnly = args.Contains("migrate");

// Erreurs HTTP homogènes : toute réponse d'erreur sans corps devient un application/problem+json (RFC 9457).
builder.Services.AddProblemDetails();
// Un nombre reste un nombre JSON : pas de « "11.90" » accepté en texte, et le contrat OpenAPI déclare « number ».
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict);
builder.Services.AddOpenApi(OpenApiSecurity.Configure);
builder.Services.AddCatalogDatabase(builder.Configuration);
if (!migrateOnly)
{
    // La commande « migrate » ne sert aucune requête : elle n'a pas besoin de Keycloak.
    builder.Services.AddCatalogAuth(builder.Configuration);
    builder.Services.AddCatalogCache(builder.Configuration);
}

builder.Services.AddHealthChecks()
    .AddDbContextCheck<CatalogDbContext>(tags: ["ready"]);
builder.Services.AddCatalogMetrics();

var app = builder.Build();

// « dotnet run -- migrate » : applique les migrations puis le seed, et s'arrête.
// Les migrations ne sont pas lancées au démarrage du service : avec plusieurs pods
// (HPA), chaque réplique migrerait. Le déploiement lance cette commande une fois.
if (migrateOnly)
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
    await db.Database.MigrateAsync();
    app.Logger.LogInformation(
        "Base du catalogue à jour : {Restaurants} restaurants, {Products} produits, {MenuItems} lignes de carte",
        await db.Restaurants.CountAsync(), await db.Products.CountAsync(), await db.MenuItems.CountAsync());
    return;
}

// Une faute dans le nom de la variable couperait Redis sans erreur : le journal dit s'il est branché.
app.Logger.LogInformation("Cache Redis : {RedisEnabled}", CatalogCache.UsesRedis(app.Configuration) ? "oui" : "non");

app.UseExceptionHandler();
// Avant l'authentification : Prometheus lit /metrics sans jeton, sur le port de gestion seulement.
app.UseCatalogMetricsEndpoint(CatalogMetrics.Port(app.Configuration));
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapCatalogEndpoints();

// Santé, sans jeton : « live » dit que le processus répond, « ready » qu'il joint sa base.
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains("ready") }).AllowAnonymous();

app.Run();

// Rend la classe Program visible des tests d'intégration (WebApplicationFactory).
public partial class Program;
