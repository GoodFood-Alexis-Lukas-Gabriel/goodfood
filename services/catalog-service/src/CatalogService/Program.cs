using CatalogService.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddCatalogDatabase(builder.Configuration);

var app = builder.Build();

// « dotnet run -- migrate » : applique les migrations puis le seed, et s'arrête.
// Les migrations ne sont pas lancées au démarrage du service : avec plusieurs pods
// (HPA), chaque réplique migrerait. Le déploiement lance cette commande une fois.
if (args.Contains("migrate"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
    await db.Database.MigrateAsync();
    app.Logger.LogInformation(
        "Base du catalogue à jour : {Restaurants} restaurants, {Products} produits, {MenuItems} lignes de carte",
        await db.Restaurants.CountAsync(), await db.Products.CountAsync(), await db.MenuItems.CountAsync());
    return;
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.Run();
