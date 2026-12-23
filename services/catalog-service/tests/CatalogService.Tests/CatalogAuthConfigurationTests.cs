using CatalogService.Auth;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CatalogService.Tests;

/// <summary>Une configuration d'authentification invalide doit empêcher le démarrage, pas faire échouer chaque requête.</summary>
public class CatalogAuthConfigurationTests
{
    private static void AddAuth(params (string Key, string Value)[] settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(s => new KeyValuePair<string, string?>(s.Key, s.Value)))
            .Build();
        new ServiceCollection().AddCatalogAuth(configuration);
    }

    [Fact]
    public void Missing_authority_is_rejected()
    {
        var error = Assert.Throws<InvalidOperationException>(() => AddAuth());
        Assert.Contains("Auth__Authority", error.Message);
    }

    [Fact]
    public void Http_authority_is_rejected_unless_explicitly_allowed()
    {
        var error = Assert.Throws<InvalidOperationException>(() =>
            AddAuth(("Auth:Authority", "http://keycloak:8080/realms/goodfood")));
        Assert.Contains("Auth__RequireHttpsMetadata=false", error.Message);
    }

    [Fact]
    public void Http_authority_is_accepted_when_explicitly_allowed()
    {
        AddAuth(("Auth:Authority", "http://keycloak:8080/realms/goodfood"), ("Auth:RequireHttpsMetadata", "false"));
    }

    [Fact]
    public void Https_authority_is_accepted()
    {
        AddAuth(("Auth:Authority", "https://keycloak.example/realms/goodfood"));
    }
}
