using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace CatalogService.Auth;

/// <summary>
/// Validation des JWT émis par Keycloak (realm « goodfood », GF-30) et règle d'accès
/// au catalogue. La gateway valide déjà le jeton (GF-29) ; le service le valide à nouveau
/// pour ne pas dépendre d'elle seule.
/// </summary>
public static class CatalogAuth
{
    /// <summary>Politique des routes du catalogue : lecture réservée aux rôles CUSTOMER et ADMIN.</summary>
    public const string ReadPolicy = "catalog:read";

    public static readonly string[] ReadRoles = ["CUSTOMER", "ADMIN"];

    public const string RoleClaimType = "role";

    public static IServiceCollection AddCatalogAuth(this IServiceCollection services, IConfiguration configuration)
    {
        var auth = configuration.GetSection("Auth");
        var authority = auth["Authority"];
        if (string.IsNullOrWhiteSpace(authority))
        {
            throw new InvalidOperationException(
                "Émetteur des jetons absent : définir Auth__Authority, l'URL du realm Keycloak " +
                "(par exemple http://localhost:8080/realms/goodfood, voir env.example).");
        }

        // Sans ce contrôle, l'erreur n'apparaîtrait qu'à la première requête et ferait échouer
        // toutes les routes, santé comprise : on préfère que le service refuse de démarrer.
        var requireHttpsMetadata = auth.GetValue("RequireHttpsMetadata", true);
        if (requireHttpsMetadata && !authority.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Auth__Authority ({authority}) n'est pas en HTTPS. Les clés de signature doivent venir d'une " +
                "source sûre ; pour un Keycloak en HTTP sur un réseau local (poste, Minikube), " +
                "définir explicitement Auth__RequireHttpsMetadata=false.");
        }

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                // Signature, émetteur et expiration sont vérifiés avec les clés publiées par Keycloak.
                options.Authority = authority;
                options.RequireHttpsMetadata = requireHttpsMetadata;
                options.MapInboundClaims = false;
                options.TokenValidationParameters.NameClaimType = "preferred_username";
                options.TokenValidationParameters.RoleClaimType = RoleClaimType;

                // Audience non vérifiée pour l'instant : décision du 18/12/2026, limite DL-10 du livret Scrum.
                options.TokenValidationParameters.ValidateAudience = false;

                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = context =>
                    {
                        KeycloakRoles.AddRealmRoles(context.Principal);
                        return Task.CompletedTask;
                    },
                };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(ReadPolicy, policy => policy.RequireRole(ReadRoles));

        return services;
    }
}
