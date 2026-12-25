using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace OrderService.Auth;

/// <summary>
/// Validation des JWT émis par Keycloak (realm « goodfood », GF-30) et règles d'accès aux
/// commandes (décision D-18). Même validation que Catalog Service : la gateway valide déjà
/// le jeton (GF-29) ; le service le valide à nouveau pour ne pas dépendre d'elle seule.
/// </summary>
public static class OrderAuth
{
    public const string CustomerRole = "CUSTOMER";

    public const string AdminRole = "ADMIN";

    /// <summary>Créer une commande : un client seulement.</summary>
    public const string CreatePolicy = "orders:create";

    /// <summary>Lire des commandes : un client (les siennes, vérifié par la route) ou un administrateur (toutes).</summary>
    public const string ReadPolicy = "orders:read";

    public const string RoleClaimType = "role";

    /// <summary>Claim qui identifie le client : l'identifiant Keycloak de l'utilisateur.</summary>
    public const string CustomerIdClaimType = "sub";

    /// <summary>Identifiant du client connecté, ou null si le jeton n'en porte pas.</summary>
    public static string? CustomerId(this ClaimsPrincipal user) => user.FindFirst(CustomerIdClaimType)?.Value;

    /// <summary>Vrai si l'utilisateur peut lire les commandes de ce client : c'est lui, ou il est ADMIN.</summary>
    public static bool CanReadOrdersOf(this ClaimsPrincipal user, string customerId) =>
        user.IsInRole(AdminRole) || (user.IsInRole(CustomerRole) && user.CustomerId() == customerId);

    public static IServiceCollection AddOrderAuth(this IServiceCollection services, IConfiguration configuration)
    {
        var auth = configuration.GetSection("Auth");
        var authority = auth["Authority"];
        if (string.IsNullOrWhiteSpace(authority))
        {
            throw new InvalidOperationException(
                "Émetteur des jetons absent : définir Auth__Authority, l'URL du realm Keycloak " +
                "(par exemple http://localhost:8080/realms/goodfood, voir env.example).");
        }

        // Sans ce contrôle, l'erreur n'apparaîtrait qu'à la première requête : on préfère que le service refuse de démarrer.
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
                options.Authority = authority;
                options.RequireHttpsMetadata = requireHttpsMetadata;
                options.MapInboundClaims = false;
                options.TokenValidationParameters.NameClaimType = "preferred_username";
                options.TokenValidationParameters.RoleClaimType = RoleClaimType;

                // Audience non vérifiée pour l'instant, comme Catalog : limite DL-10 du livret Scrum.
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
            // Sans « sub », on ne sait pas à qui appartient la commande : refus.
            .AddPolicy(CreatePolicy, policy => policy.RequireRole(CustomerRole).RequireClaim(CustomerIdClaimType))
            .AddPolicy(ReadPolicy, policy => policy.RequireRole(CustomerRole, AdminRole));

        return services;
    }
}
