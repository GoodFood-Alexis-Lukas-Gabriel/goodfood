using CatalogService.Auth;
using CatalogService.Data;
using Microsoft.AspNetCore.Http.HttpResults;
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

    private static async Task<Ok<List<RestaurantResponse>>> ListRestaurants(
        CatalogDbContext db, CancellationToken cancellationToken)
    {
        var restaurants = await db.Restaurants.AsNoTracking()
            .OrderBy(r => r.Name)
            .Select(r => new RestaurantResponse(r.Id, r.Name, r.Address, r.City))
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(restaurants);
    }

    private static async Task<Results<Ok<RestaurantResponse>, ProblemHttpResult>> GetRestaurant(
        Guid restaurantId, CatalogDbContext db, CancellationToken cancellationToken)
    {
        var restaurant = await db.Restaurants.AsNoTracking()
            .Where(r => r.Id == restaurantId)
            .Select(r => new RestaurantResponse(r.Id, r.Name, r.Address, r.City))
            .FirstOrDefaultAsync(cancellationToken);

        return restaurant is null ? RestaurantNotFound(restaurantId) : TypedResults.Ok(restaurant);
    }

    private static async Task<Results<Ok<List<MenuItemResponse>>, ProblemHttpResult>> GetMenu(
        Guid restaurantId, CatalogDbContext db, CancellationToken cancellationToken)
    {
        if (!await db.Restaurants.AnyAsync(r => r.Id == restaurantId, cancellationToken))
        {
            return RestaurantNotFound(restaurantId);
        }

        // Les produits indisponibles restent dans la carte, avec IsAvailable = false :
        // le client voit qu'ils existent mais ne peut pas les commander.
        var menu = await db.MenuItems.AsNoTracking()
            .Where(m => m.RestaurantId == restaurantId)
            .OrderBy(m => m.Product!.Category).ThenBy(m => m.Product!.Name)
            .Select(m => new MenuItemResponse(
                m.Id, m.ProductId, m.Product!.Name, m.Product.Description, m.Product.Category, m.Price, m.IsAvailable))
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(menu);
    }

    private static ProblemHttpResult RestaurantNotFound(Guid restaurantId) =>
        TypedResults.Problem(
            statusCode: StatusCodes.Status404NotFound,
            title: "Restaurant introuvable",
            detail: $"Aucun restaurant n'a l'identifiant {restaurantId}.");
}
