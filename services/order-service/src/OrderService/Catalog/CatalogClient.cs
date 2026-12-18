using System.Net;
using System.Net.Http.Headers;

namespace OrderService.Catalog;

/// <summary>
/// Ligne de la carte telle que Catalog Service la renvoie
/// (contrat : apis/openapi/catalog-service.v1.json, schéma MenuItemResponse).
/// Seuls les champs utiles à la commande sont lus.
/// </summary>
public record CatalogMenuItem(Guid Id, string Name, decimal Price, bool IsAvailable);

/// <summary>Catalog Service n'a pas répondu, ou pas comme prévu : la commande ne peut pas être vérifiée.</summary>
public class CatalogUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// Lit la carte d'un restaurant dans Catalog Service (décision D-17). L'appel porte le jeton
/// du client : Catalog applique ses propres règles d'accès (D-13), et Order n'a pas besoin
/// d'un compte de service.
/// </summary>
public class CatalogClient(HttpClient http, ILogger<CatalogClient> logger)
{
    public const string CorrelationHeader = "X-Correlation-Id";

    /// <summary>La carte du restaurant, ou null si Catalog ne connaît pas ce restaurant.</summary>
    /// <exception cref="CatalogUnavailableException">Catalog injoignable, trop lent ou en erreur.</exception>
    public async Task<IReadOnlyList<CatalogMenuItem>?> GetMenuAsync(
        Guid restaurantId,
        AuthenticationHeaderValue? authorization,
        string? correlationId,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"restaurants/{restaurantId}/menu");
        request.Headers.Authorization = authorization;
        if (!string.IsNullOrWhiteSpace(correlationId))
        {
            request.Headers.TryAddWithoutValidation(CorrelationHeader, correlationId);
        }

        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            if (!response.IsSuccessStatusCode)
            {
                // Le jeton n'apparaît jamais dans les logs : seulement le statut renvoyé par Catalog.
                logger.LogWarning("Catalog a répondu {StatusCode} pour la carte du restaurant {RestaurantId}",
                    (int)response.StatusCode, restaurantId);
                throw new CatalogUnavailableException($"Catalog a répondu {(int)response.StatusCode}.");
            }

            return await response.Content.ReadFromJsonAsync<List<CatalogMenuItem>>(cancellationToken)
                ?? throw new CatalogUnavailableException("Carte vide ou illisible.");
        }
        catch (Exception error) when (error is HttpRequestException or System.Text.Json.JsonException
                                          || (error is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning(error, "Carte du restaurant {RestaurantId} illisible dans Catalog", restaurantId);
            throw new CatalogUnavailableException("Catalog est injoignable ou trop lent.", error);
        }
    }
}

public static class CatalogClientRegistration
{
    public static IServiceCollection AddCatalogClient(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection("Catalog");
        var baseUrl = section["BaseUrl"];
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            throw new InvalidOperationException(
                "Adresse de Catalog Service absente : définir Catalog__BaseUrl " +
                "(par exemple http://catalog-service:8080/, voir env.example).");
        }

        services.AddHttpClient<CatalogClient>(client =>
        {
            // La barre finale garde le chemin de base quand on y ajoute « restaurants/… ».
            client.BaseAddress = new Uri(baseUrl.EndsWith('/') ? baseUrl : baseUrl + "/");
            client.Timeout = TimeSpan.FromSeconds(section.GetValue("TimeoutSeconds", 5));
        });

        return services;
    }
}
