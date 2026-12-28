using Microsoft.Extensions.Caching.Hybrid;
using StackExchange.Redis;

namespace CatalogService.Data;

/// <summary>
/// Cache des lectures du catalogue (GF-106) : <c>HybridCache</c>, avec Redis derrière quand
/// l'adresse est donnée. Au pic du midi, cent clients qui ouvrent la même carte font une seule
/// lecture de la base par copie de Catalog, et Redis partage cette lecture entre les copies.
/// Sans Redis, chaque copie garde les lectures dans sa propre mémoire.
/// </summary>
public static class CatalogCache
{
    /// <summary>Nom de l'adresse Redis : « ConnectionStrings:Redis », ou la variable d'environnement ConnectionStrings__Redis.</summary>
    public const string ConnectionStringName = "Redis";

    /// <summary>
    /// Durée d'une entrée dans Redis. Rien dans Catalog ne modifie un prix aujourd'hui (seul le
    /// seed de « migrate » écrit) : un prix changé dans la base est servi au plus tard après ce délai.
    /// Order fige le prix qu'il lit (risque APP-2) : la durée reste courte.
    /// </summary>
    public static readonly TimeSpan Expiration = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Durée d'une entrée dans la mémoire de chaque copie. Vider une entrée ne vide que Redis et la
    /// mémoire de la copie qui le fait : les autres copies gardent l'ancienne valeur jusqu'à ce délai.
    /// </summary>
    public static readonly TimeSpan LocalExpiration = TimeSpan.FromSeconds(5);

    public const string RestaurantsKey = "restaurants";

    public static string RestaurantKey(Guid restaurantId) => $"restaurant:{restaurantId}";

    public static string MenuKey(Guid restaurantId) => $"menu:{restaurantId}";

    public static bool UsesRedis(IConfiguration configuration) =>
        !string.IsNullOrEmpty(configuration.GetConnectionString(ConnectionStringName));

    public static IServiceCollection AddCatalogCache(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHybridCache(options => options.DefaultEntryOptions = new HybridCacheEntryOptions
        {
            Expiration = Expiration,
            LocalCacheExpiration = LocalExpiration,
        });

        if (!UsesRedis(configuration))
        {
            return services;
        }

        // L'adresse porte déjà des délais courts (connectTimeout, syncTimeout) : on la prend telle quelle.
        var redisAddress = configuration.GetConnectionString(ConnectionStringName)!;
        return services.AddStackExchangeRedisCache(options =>
        {
            options.ConfigurationOptions = ConfigurationOptions.Parse(redisAddress);
            // Redis coupé : passer tout de suite à la base, au lieu de garder les commandes en attente.
            // Avec la file d'attente par défaut, la première lecture attend de 7 à 15 s, et Order abandonne après 5 s.
            options.ConfigurationOptions.BacklogPolicy = BacklogPolicy.FailFast;
        });
    }
}
