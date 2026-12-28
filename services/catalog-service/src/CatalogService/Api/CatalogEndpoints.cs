using CatalogService.Auth;
using CatalogService.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.EntityFrameworkCore;

namespace CatalogService.Api;

/// <summary>
/// Routes de lecture du catalogue. Le service les expose sans préfixe ; la gateway
/// les publie sous <c>/catalog/**</c> (GF-28).
/// </summary>
public static class CatalogEndpoints
{
    public static IEndpointRouteBuilder MapCatalogEndpoints(this IEndpointRouteBuilder app)
    {
        var restaurants = app.MapGroup("/restaurants")
            .WithTags("Restaurants")
            .RequireAuthorization(CatalogAuth.ReadPolicy)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        restaurants.MapGet("/", ListRestaurants)
            .WithName("ListRestaurants")
            .WithSummary("Lister les restaurants");

        restaurants.MapGet("/{restaurantId:guid}", GetRestaurant)
            .WithName("GetRestaurant")
            .WithSummary("Lire un restaurant")
            .ProducesProblem(StatusCodes.Status404NotFound);

        restaurants.MapGet("/{restaurantId:guid}/menu", GetMenu)
            .WithName("GetRestaurantMenu")
            .WithSummary("Lire la carte d'un restaurant, avec les prix et la disponibilité de chaque produit")
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    // Le CancellationToken de la requête n'est pas transmis au cache, ni à la lecture : les requêtes
    // qui demandent la même entrée en même temps attendent la lecture de la première, faite avec son
    // DbContext. Si la première était annulée, les autres recevraient l'erreur à sa place.

    private static async Task<Ok<List<RestaurantResponse>>> ListRestaurants(CatalogDbContext db, HybridCache cache)
    {
        var restaurants = await cache.GetOrCreateAsync(CatalogCache.RestaurantsKey, async _ => await ReadRestaurants(db));

        return TypedResults.Ok(restaurants);
    }

    private static async Task<Results<Ok<RestaurantResponse>, ProblemHttpResult>> GetRestaurant(
        Guid restaurantId, CatalogDbContext db, HybridCache cache)
    {
        var restaurant = await cache.GetOrCreateAsync(
            CatalogCache.RestaurantKey(restaurantId), async _ => await ReadRestaurant(restaurantId, db));

        return restaurant is null ? RestaurantNotFound(restaurantId) : TypedResults.Ok(restaurant);
    }

    private static async Task<Results<Ok<List<MenuItemResponse>>, ProblemHttpResult>> GetMenu(
        Guid restaurantId, CatalogDbContext db, HybridCache cache)
    {
        var menu = await cache.GetOrCreateAsync(CatalogCache.MenuKey(restaurantId), async _ => await ReadMenu(restaurantId, db));

        return menu is null ? RestaurantNotFound(restaurantId) : TypedResults.Ok(menu);
    }

    private static Task<List<RestaurantResponse>> ReadRestaurants(CatalogDbContext db) =>
        db.Restaurants.AsNoTracking()
            .OrderBy(r => r.Name)
            .Select(r => new RestaurantResponse(r.Id, r.Name, r.Address, r.City))
            .ToListAsync();

    /// <returns><c>null</c> si le restaurant n'existe pas.</returns>
    private static Task<RestaurantResponse?> ReadRestaurant(Guid restaurantId, CatalogDbContext db) =>
        db.Restaurants.AsNoTracking()
            .Where(r => r.Id == restaurantId)
            .Select(r => new RestaurantResponse(r.Id, r.Name, r.Address, r.City))
            .FirstOrDefaultAsync();

    /// <returns><c>null</c> si le restaurant n'existe pas.</returns>
    private static async Task<List<MenuItemResponse>?> ReadMenu(Guid restaurantId, CatalogDbContext db)
    {
        if (!await db.Restaurants.AnyAsync(r => r.Id == restaurantId))
        {
            return null;
        }

        // Les produits indisponibles restent dans la carte, avec IsAvailable = false :
        // le client voit qu'ils existent mais ne peut pas les commander.
        return await db.MenuItems.AsNoTracking()
            .Where(m => m.RestaurantId == restaurantId)
            .OrderBy(m => m.Product!.Category).ThenBy(m => m.Product!.Name)
            .Select(m => new MenuItemResponse(
                m.Id, m.ProductId, m.Product!.Name, m.Product.Description, m.Product.Category, m.Price, m.IsAvailable))
            .ToListAsync();
    }

    private static ProblemHttpResult RestaurantNotFound(Guid restaurantId) =>
        TypedResults.Problem(
            statusCode: StatusCodes.Status404NotFound,
            title: "Restaurant introuvable",
            detail: $"Aucun restaurant n'a l'identifiant {restaurantId}.");
}
