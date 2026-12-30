namespace CatalogService.Domain;

/// <summary>Une ligne de commande telle que le client l'a composée : l'article choisi et le prix qu'il a vu.</summary>
public record OrderLineRequest(Guid MenuItemId, decimal UnitPrice);

/// <summary>Raison pour laquelle le catalogue refuse une ligne de commande.</summary>
public enum OrderLineRejection
{
    /// <summary>L'article n'existe pas dans le catalogue.</summary>
    UnknownItem,

    /// <summary>L'article existe, mais sur la carte d'un autre restaurant que celui de la commande.</summary>
    OtherRestaurant,

    /// <summary>L'article est sur la carte mais indisponible.</summary>
    Unavailable,

    /// <summary>Le prix vu par le client n'est plus celui du catalogue (page périmée ou prix modifié).</summary>
    PriceChanged,
}

/// <summary>
/// Règles de disponibilité et de prix : une commande ne doit partir au paiement que si
/// chaque ligne correspond à un article disponible du restaurant, au prix du catalogue.
/// Risque APP-2 de la stratégie de tests ; le branchement à la Saga (messages RabbitMQ)
/// attend les contrats de GF-70 et la confirmation de l'équipe (décision D-14).
/// </summary>
public static class OrderLineRules
{
    /// <summary>Contrôle une ligne. <paramref name="item"/> est l'article trouvé au catalogue, ou null.</summary>
    public static OrderLineRejection? Check(Guid restaurantId, OrderLineRequest line, MenuItem? item)
    {
        if (item is null || item.Id != line.MenuItemId)
        {
            return OrderLineRejection.UnknownItem;
        }

        if (item.RestaurantId != restaurantId)
        {
            return OrderLineRejection.OtherRestaurant;
        }

        if (!item.IsAvailable)
        {
            return OrderLineRejection.Unavailable;
        }

        // Comparaison exacte : le prix est un decimal à deux chiffres, sans arrondi flottant.
        return line.UnitPrice == item.Price ? null : OrderLineRejection.PriceChanged;
    }

    /// <summary>
    /// Contrôle toutes les lignes d'une commande et renvoie les lignes refusées, avec leur raison.
    /// Une liste vide signifie que la commande peut partir au paiement.
    /// </summary>
    public static IReadOnlyList<(OrderLineRequest Line, OrderLineRejection Reason)> CheckAll(
        Guid restaurantId,
        IEnumerable<OrderLineRequest> lines,
        IReadOnlyDictionary<Guid, MenuItem> catalogItems)
    {
        var rejected = new List<(OrderLineRequest, OrderLineRejection)>();
        foreach (var line in lines)
        {
            var reason = Check(restaurantId, line, catalogItems.GetValueOrDefault(line.MenuItemId));
            if (reason is { } r)
            {
                rejected.Add((line, r));
            }
        }

        return rejected;
    }
}
