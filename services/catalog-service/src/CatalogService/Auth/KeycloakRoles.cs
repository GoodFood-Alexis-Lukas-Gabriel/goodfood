using System.Security.Claims;
using System.Text.Json;

namespace CatalogService.Auth;

/// <summary>
/// Keycloak place les rôles du realm dans un objet JSON :
/// <c>"realm_access": { "roles": ["CUSTOMER", …] }</c>. ASP.NET Core ne le lit pas
/// tout seul : on recopie chaque rôle dans un claim <see cref="CatalogAuth.RoleClaimType"/>.
/// </summary>
public static class KeycloakRoles
{
    public const string RealmAccessClaimType = "realm_access";

    public static void AddRealmRoles(ClaimsPrincipal? principal)
    {
        if (principal?.Identity is not ClaimsIdentity identity)
        {
            return;
        }

        foreach (var role in ReadRealmRoles(identity.FindFirst(RealmAccessClaimType)?.Value))
        {
            if (!identity.HasClaim(CatalogAuth.RoleClaimType, role))
            {
                identity.AddClaim(new Claim(CatalogAuth.RoleClaimType, role));
            }
        }
    }

    /// <summary>Rôles lus dans la valeur du claim, ou aucun si le claim est absent ou mal formé.</summary>
    public static IReadOnlyList<string> ReadRealmRoles(string? realmAccessJson)
    {
        if (string.IsNullOrWhiteSpace(realmAccessJson))
        {
            return [];
        }

        try
        {
            using var document = JsonDocument.Parse(realmAccessJson);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("roles", out var roles)
                || roles.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            return roles.EnumerateArray()
                .Where(r => r.ValueKind == JsonValueKind.String)
                .Select(r => r.GetString()!)
                .ToList();
        }
        catch (JsonException)
        {
            // Un claim illisible ne donne aucun rôle : l'accès sera refusé (403), pas accordé.
            return [];
        }
    }
}
