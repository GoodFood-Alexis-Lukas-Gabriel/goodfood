using System.Net.Http.Headers;
using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrderService.Auth;
using OrderService.Catalog;
using OrderService.Data;
using OrderService.Domain;

namespace OrderService.Api;

/// <summary>
/// Routes des commandes. Le client est toujours celui du jeton (claim « sub ») : il n'est
/// jamais lu dans le corps de la requête.
/// </summary>
public static class OrderEndpoints
{
    public const string IdempotencyKeyHeader = "Idempotency-Key";

    /// <summary>Nombre de commandes renvoyées par la liste d'un client, les plus récentes d'abord.</summary>
    public const int CustomerOrdersLimit = 50;

    public static IEndpointRouteBuilder MapOrderEndpoints(this IEndpointRouteBuilder app)
    {
        var orders = app.MapGroup("/orders")
            .WithTags("Orders")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        orders.MapPost("/", PlaceOrder)
            .RequireAuthorization(OrderAuth.CreatePolicy)
            .WithName("PlaceOrder")
            .WithSummary("Créer une commande à partir du panier")
            .WithDescription(
                "Le libellé et le prix de chaque article sont lus dans Catalog au moment de la commande, puis figés. " +
                "Avec l'en-tête Idempotency-Key, une demande renvoyée avec la même clé renvoie la commande déjà créée (200) ; " +
                "la même clé avec un autre panier renvoie 409.")
            .Produces<OrderResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        orders.MapGet("/{orderId:guid}", GetOrder)
            .RequireAuthorization(OrderAuth.ReadPolicy)
            .WithName("GetOrder")
            .WithSummary("Lire une commande et son statut")
            .WithDescription("Un client ne lit que ses commandes (403 sinon) ; un ADMIN les lit toutes.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet("/customers/{customerId}/orders", ListCustomerOrders)
            .WithTags("Orders")
            .RequireAuthorization(OrderAuth.ReadPolicy)
            .WithName("ListCustomerOrders")
            .WithSummary($"Lister les commandes d'un client, les plus récentes d'abord ({CustomerOrdersLimit} au plus)")
            .WithDescription("customerId est l'identifiant Keycloak du client (claim sub). Un client ne liste que ses commandes (403 sinon).")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        return app;
    }

    private static async Task<Results<Created<OrderResponse>, Ok<OrderResponse>, ProblemHttpResult>> PlaceOrder(
        PlaceOrderRequest request,
        [FromHeader(Name = IdempotencyKeyHeader)] string? idempotencyKey,
        HttpContext http,
        OrderPlacement placement,
        CancellationToken cancellationToken)
    {
        // La politique CreatePolicy exige le claim « sub » : il est présent ici.
        var customerId = http.User.CustomerId()!;
        AuthenticationHeaderValue.TryParse(http.Request.Headers.Authorization, out var authorization);

        try
        {
            var result = await placement.PlaceAsync(
                customerId,
                request,
                idempotencyKey,
                authorization,
                http.Request.Headers[CatalogClient.CorrelationHeader].FirstOrDefault(),
                cancellationToken);

            var response = OrderResponse.From(result.Order);
            return result.Replayed ? TypedResults.Ok(response) : TypedResults.Created($"/orders/{response.Id}", response);
        }
        catch (OrderRuleException error)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status422UnprocessableEntity,
                title: "Commande refusée",
                detail: error.Message,
                extensions: new Dictionary<string, object?> { ["code"] = error.Violation.ToString() });
        }
        catch (IdempotencyConflictException error)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Clé d'idempotence déjà utilisée",
                detail: error.Message,
                extensions: new Dictionary<string, object?> { ["orderId"] = error.ExistingOrderId });
        }
        catch (CatalogUnavailableException)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Catalogue indisponible",
                detail: "Les prix ne peuvent pas être vérifiés pour l'instant. Réessayer avec la même clé d'idempotence.");
        }
    }

    private static async Task<Results<Ok<OrderResponse>, ProblemHttpResult>> GetOrder(
        Guid orderId, ClaimsPrincipal user, OrderDbContext db, CancellationToken cancellationToken)
    {
        var order = await db.Orders.AsNoTracking().Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);

        if (order is null)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Commande introuvable",
                detail: $"Aucune commande n'a l'identifiant {orderId}.");
        }

        return user.CanReadOrdersOf(order.CustomerId) ? TypedResults.Ok(OrderResponse.From(order)) : Forbidden();
    }

    private static async Task<Results<Ok<List<OrderResponse>>, ProblemHttpResult>> ListCustomerOrders(
        string customerId, ClaimsPrincipal user, OrderDbContext db, CancellationToken cancellationToken)
    {
        if (!user.CanReadOrdersOf(customerId))
        {
            return Forbidden();
        }

        var orders = await db.Orders.AsNoTracking().Include(o => o.Items)
            .Where(o => o.CustomerId == customerId)
            .OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id)
            .Take(CustomerOrdersLimit)
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(orders.Select(OrderResponse.From).ToList());
    }

    private static ProblemHttpResult Forbidden() =>
        TypedResults.Problem(
            statusCode: StatusCodes.Status403Forbidden,
            title: "Accès refusé",
            detail: "Cette commande appartient à un autre client.");
}
