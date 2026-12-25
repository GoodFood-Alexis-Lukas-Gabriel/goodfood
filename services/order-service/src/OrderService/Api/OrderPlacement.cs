using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using OrderService.Catalog;
using OrderService.Data;
using OrderService.Domain;
using OrderService.Messaging;
using OrderService.Observability;

namespace OrderService.Api;

/// <summary>La clé d'idempotence a déjà servi à ce client pour un autre panier.</summary>
public class IdempotencyConflictException(Guid existingOrderId)
    : Exception("Cette clé d'idempotence a déjà servi pour une autre commande.")
{
    public Guid ExistingOrderId { get; } = existingOrderId;
}

/// <summary>Résultat d'une création : la commande, et si elle existait déjà (même clé d'idempotence).</summary>
public record PlacementResult(Order Order, bool Replayed);

/// <summary>
/// Crée une commande à partir du panier : relit la carte dans Catalog (D-17), fige le libellé
/// et le prix de chaque article, applique les règles de la commande et l'enregistre.
/// Avec une clé d'idempotence, une demande renvoyée retrouve la commande déjà créée.
/// </summary>
public class OrderPlacement(OrderDbContext db, CatalogClient catalog, TimeProvider clock, OrderMetrics metrics)
{
    /// <exception cref="OrderRuleException">Panier refusé.</exception>
    /// <exception cref="IdempotencyConflictException">Clé déjà utilisée pour un autre panier.</exception>
    /// <exception cref="CatalogUnavailableException">Catalog ne répond pas.</exception>
    public async Task<PlacementResult> PlaceAsync(
        string customerId,
        PlaceOrderRequest request,
        string? idempotencyKey,
        AuthenticationHeaderValue? authorization,
        string? correlationId,
        CancellationToken cancellationToken)
    {
        var items = request.Items ?? [];
        correlationId = CorrelationIds.OrNew(correlationId);
        if (idempotencyKey is not null
            && (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > OrderIdempotency.MaxKeyLength))
        {
            throw new OrderRuleException(
                OrderRuleViolation.InvalidIdempotencyKey,
                $"L'en-tête Idempotency-Key fait de 1 à {OrderIdempotency.MaxKeyLength} caractères.");
        }

        var idempotency = idempotencyKey is null ? null : new OrderIdempotency(idempotencyKey, Fingerprint(request, items));

        if (idempotency is not null && await FindReplayAsync(customerId, idempotency, cancellationToken) is { } replay)
        {
            return replay;
        }

        // Ce qui se vérifie sans Catalog est vérifié avant de l'appeler.
        if (request.RestaurantId == Guid.Empty)
        {
            throw new OrderRuleException(OrderRuleViolation.MissingRestaurant, "Restaurant absent.");
        }

        if (items.Count == 0)
        {
            throw new OrderRuleException(OrderRuleViolation.EmptyOrder, "Une commande contient au moins un article.");
        }

        if (request.DeliveryAddress is null)
        {
            throw new OrderRuleException(OrderRuleViolation.MissingDeliveryAddress, "Adresse de livraison absente.");
        }

        var unknownRestaurant = new OrderRuleException(OrderRuleViolation.UnknownRestaurant, $"Le restaurant {request.RestaurantId} n'existe pas.");
        var restaurant = await catalog.GetRestaurantAsync(request.RestaurantId, authorization, correlationId, cancellationToken)
            ?? throw unknownRestaurant;
        var menu = await catalog.GetMenuAsync(request.RestaurantId, authorization, correlationId, cancellationToken)
            ?? throw unknownRestaurant;
        var menuById = menu.ToDictionary(m => m.Id);

        var lines = items.Select(item => ToLine(item, menuById)).ToList();
        var delivery = new OrderDelivery(
            restaurant.Name,
            new PostalAddress(restaurant.Address, PostalCode: null, restaurant.City, Country: null),
            request.DeliveryAddress.ToDomain());
        var order = Order.Place(customerId, request.RestaurantId, delivery, lines, clock.GetUtcNow(), request.ExpectedTotal, idempotency);

        // Même transaction que la commande : pas de commande sans son OrderPlaced, ni l'inverse (outbox).
        db.Orders.Add(order);
        db.OutboxMessages.Add(OutboxMessage.OrderPlaced(order, correlationId));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            metrics.OrderPlaced();
            return new PlacementResult(order, Replayed: false);
        }
        catch (DbUpdateException error) when (idempotency is not null && IsIdempotencyViolation(error))
        {
            // Deux requêtes simultanées avec la même clé : l'autre a créé la commande la première.
            db.ChangeTracker.Clear();
            return await FindReplayAsync(customerId, idempotency, cancellationToken)
                ?? throw new InvalidOperationException("Commande introuvable après un conflit d'idempotence.", error);
        }
    }

    private async Task<PlacementResult?> FindReplayAsync(
        string customerId, OrderIdempotency idempotency, CancellationToken cancellationToken)
    {
        var existing = await db.Orders.AsNoTracking().Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.CustomerId == customerId && o.IdempotencyKey == idempotency.Key, cancellationToken);

        if (existing is null)
        {
            return null;
        }

        return existing.RequestFingerprint == idempotency.RequestFingerprint
            ? new PlacementResult(existing, Replayed: true)
            : throw new IdempotencyConflictException(existing.Id);
    }

    private static OrderLine ToLine(PlaceOrderItem item, IReadOnlyDictionary<Guid, CatalogMenuItem> menu)
    {
        // La carte n'a que les articles du restaurant : un article d'un autre restaurant est inconnu ici.
        if (!menu.TryGetValue(item.MenuItemId, out var menuItem))
        {
            throw new OrderRuleException(OrderRuleViolation.UnknownMenuItem, $"L'article {item.MenuItemId} n'est pas sur la carte de ce restaurant.");
        }

        if (!menuItem.IsAvailable)
        {
            throw new OrderRuleException(OrderRuleViolation.UnavailableMenuItem, $"« {menuItem.Name} » n'est pas disponible.");
        }

        return new OrderLine(menuItem.Id, menuItem.Name, menuItem.Price, item.Quantity);
    }

    /// <summary>
    /// Empreinte du panier : restaurant, articles triés et quantités, total attendu, adresse de
    /// livraison. L'ordre des articles dans la requête ne change pas l'empreinte.
    /// </summary>
    public static string Fingerprint(PlaceOrderRequest request, IEnumerable<PlaceOrderItem> items)
    {
        var canonical = new StringBuilder()
            .Append(request.RestaurantId.ToString("N"))
            .Append('|')
            .AppendJoin(';', items.OrderBy(i => i.MenuItemId).ThenBy(i => i.Quantity)
                .Select(i => $"{i.MenuItemId:N}x{i.Quantity.ToString(CultureInfo.InvariantCulture)}"))
            .Append('|')
            // 23.8 et 23.80 sont le même total : on normalise l'écriture.
            .Append(request.ExpectedTotal?.ToString("0.00####", CultureInfo.InvariantCulture) ?? "-")
            .Append('|')
            .Append(JsonSerializer.Serialize(request.DeliveryAddress))
            .ToString();

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }

    private static bool IsIdempotencyViolation(DbUpdateException error) =>
        error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } postgres
        && postgres.ConstraintName == OrderDbContext.IdempotencyIndexName;
}
