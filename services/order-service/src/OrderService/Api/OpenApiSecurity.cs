using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace OrderService.Api;

/// <summary>
/// Déclare dans le contrat OpenAPI que les routes protégées attendent un JWT
/// (en-tête « Authorization: Bearer … ») et que les routes anonymes n'en attendent pas.
/// </summary>
public static class OpenApiSecurity
{
    public const string SchemeName = "Bearer";

    public static void Configure(OpenApiOptions options)
    {
        options.AddDocumentTransformer((document, _, _) =>
        {
            document.Info.Title = "GoodFood Order API";
            document.Info.Description =
                "Création et consultation des commandes. Publiée par la gateway (GF-28).";

            // Le serveur dépend de l'environnement (gateway, poste local) : il n'appartient pas au contrat.
            document.Servers = [];

            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
            document.Components.SecuritySchemes[SchemeName] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "Jeton d'accès Keycloak du realm goodfood. Création : CUSTOMER ; lecture : CUSTOMER (ses commandes) et ADMIN.",
            };
            return Task.CompletedTask;
        });

        options.AddOperationTransformer((operation, context, _) =>
        {
            var metadata = context.Description.ActionDescriptor.EndpointMetadata;
            if (metadata.OfType<IAllowAnonymous>().Any() || !metadata.OfType<IAuthorizeData>().Any())
            {
                return Task.CompletedTask;
            }

            operation.Security ??= [];
            operation.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(SchemeName, context.Document)] = [],
            });
            return Task.CompletedTask;
        });
    }
}
