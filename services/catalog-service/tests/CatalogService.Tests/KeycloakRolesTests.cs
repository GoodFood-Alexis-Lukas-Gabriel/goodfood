using CatalogService.Auth;

namespace CatalogService.Tests;

public class KeycloakRolesTests
{
    [Fact]
    public void Reads_the_realm_roles()
    {
        var roles = KeycloakRoles.ReadRealmRoles("""{"roles":["CUSTOMER","offline_access"]}""");

        Assert.Equal(["CUSTOMER", "offline_access"], roles);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("pas du json")]
    [InlineData("""["CUSTOMER"]""")]
    [InlineData("""{"roles":"CUSTOMER"}""")]
    [InlineData("""{"autre":["CUSTOMER"]}""")]
    public void Missing_or_malformed_claim_gives_no_role(string? realmAccess)
    {
        Assert.Empty(KeycloakRoles.ReadRealmRoles(realmAccess));
    }
}
