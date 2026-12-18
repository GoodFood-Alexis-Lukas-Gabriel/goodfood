using OrderService.Data;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOrderDatabase(builder.Configuration);
builder.Services.AddHealthChecks()
    .AddDbContextCheck<OrderDbContext>(tags: ["ready"]);

var app = builder.Build();

// « dotnet run -- migrate » : applique les migrations et s'arrête. Les migrations ne sont
// pas lancées au démarrage du service : avec plusieurs pods (HPA), chaque réplique migrerait.
if (args.Contains("migrate"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<OrderDbContext>();
    await db.Database.MigrateAsync();
    app.Logger.LogInformation("Base des commandes à jour : {Orders} commandes", await db.Orders.CountAsync());
    return;
}

// Les routes de commande arrivent avec GF-38.

// Santé : « live » dit que le processus répond, « ready » qu'il joint sa base.
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains("ready") });

app.Run();

// Rend la classe Program visible des tests d'intégration (WebApplicationFactory).
public partial class Program;
