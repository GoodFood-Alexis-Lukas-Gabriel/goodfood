using System.Net;
using System.Net.Http.Json;
using System.Text;
using CatalogService.Api;
using CatalogService.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;

namespace CatalogService.Tests;

public class CatalogApiTests(CatalogApiFactory factory) : IClassFixture<CatalogApiFactory>
{
    private const string ProblemJson = "application/problem+json";

    private static string Menu(Guid restaurantId) => $"/restaurants/{restaurantId}/menu";

    // --- Lecture du catalogue ---------------------------------------------------------------

    [Fact]
    public async Task Customer_lists_the_demo_restaurants()
    {
        var restaurants = await factory.CreateClientWithRoles("CUSTOMER")
            .GetFromJsonAsync<List<RestaurantResponse>>("/restaurants");

        Assert.NotNull(restaurants);
        Assert.Equal(CatalogSeedData.Restaurants().Count, restaurants.Count);
        Assert.Contains(restaurants, r => r.Id == CatalogSeedData.LilleRestaurantId && r.City == "Lille");
    }

    [Fact]
    public async Task Customer_reads_one_restaurant()
    {
        var restaurant = await factory.CreateClientWithRoles("CUSTOMER")
            .GetFromJsonAsync<RestaurantResponse>($"/restaurants/{CatalogSeedData.LilleRestaurantId}");

        Assert.Equal("GoodFood Lille Centre", restaurant!.Name);
    }

    [Fact]
    public async Task Menu_returns_prices_and_availability_of_the_restaurant()
    {
        var menu = await factory.CreateClientWithRoles("CUSTOMER")
            .GetFromJsonAsync<List<MenuItemResponse>>(Menu(CatalogSeedData.LilleRestaurantId));

        var expected = CatalogSeedData.MenuItems().Where(m => m.RestaurantId == CatalogSeedData.LilleRestaurantId).ToList();
        Assert.Equal(expected.Count, menu!.Count);

        var burger = Assert.Single(menu, m => m.ProductId == CatalogSeedData.ClassicBurgerId);
        Assert.Equal(11.90m, burger.Price);
        Assert.True(burger.IsAvailable);
        Assert.Equal("Burger classique", burger.Name);

        // Un produit indisponible reste visible, marqué comme tel.
        Assert.Contains(menu, m => m.ProductId == CatalogSeedData.CaesarSaladId && !m.IsAvailable);
    }

    [Fact]
    public async Task The_same_product_has_the_price_of_each_restaurant()
    {
        var client = factory.CreateClientWithRoles("CUSTOMER");
        var lille = await client.GetFromJsonAsync<List<MenuItemResponse>>(Menu(CatalogSeedData.LilleRestaurantId));
        var bruxelles = await client.GetFromJsonAsync<List<MenuItemResponse>>(Menu(CatalogSeedData.BruxellesRestaurantId));

        Assert.NotNull(lille);
        Assert.NotNull(bruxelles);
        Assert.Equal(11.90m, lille.Single(m => m.ProductId == CatalogSeedData.ClassicBurgerId).Price);
        Assert.Equal(12.90m, bruxelles.Single(m => m.ProductId == CatalogSeedData.ClassicBurgerId).Price);
        Assert.DoesNotContain(bruxelles, m => m.ProductId == CatalogSeedData.CaesarSaladId);
    }

    [Fact]
    public async Task Admin_can_read_the_catalog()
    {
        var response = await factory.CreateClientWithRoles("ADMIN").GetAsync("/restaurants");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // --- Erreurs homogènes (problem+json) ---------------------------------------------------

    [Theory]
    [InlineData("/restaurants/{0}")]
    [InlineData("/restaurants/{0}/menu")]
    public async Task Unknown_restaurant_returns_a_404_problem(string pathFormat)
    {
        var unknownId = Guid.NewGuid();
        var response = await factory.CreateClientWithRoles("CUSTOMER").GetAsync(string.Format(pathFormat, unknownId));

        var problem = await AssertProblem(response, HttpStatusCode.NotFound);
        Assert.Equal("Restaurant introuvable", problem.Title);
        Assert.Contains(unknownId.ToString(), problem.Detail);
    }

    [Fact]
    public async Task Malformed_identifier_returns_a_404_problem()
    {
        var response = await factory.CreateClientWithRoles("CUSTOMER").GetAsync("/restaurants/pas-un-guid");

        await AssertProblem(response, HttpStatusCode.NotFound);
    }

    // --- Authentification et rôles ----------------------------------------------------------

    [Theory]
    [InlineData("/restaurants")]
    [InlineData("/restaurants/0b6f1c2a-0001-4000-8000-000000000001")]
    [InlineData("/restaurants/0b6f1c2a-0001-4000-8000-000000000001/menu")]
    public async Task Request_without_token_returns_a_401_problem(string path)
    {
        var response = await factory.CreateClient().GetAsync(path);

        await AssertProblem(response, HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("COURIER")]
    [InlineData("customer")]
    public async Task Token_without_an_allowed_role_returns_a_403_problem(string role)
    {
        var response = await factory.CreateClientWithRoles(role).GetAsync("/restaurants");

        await AssertProblem(response, HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Token_without_any_role_returns_a_403_problem()
    {
        var response = await factory.CreateClientWithRoles().GetAsync("/restaurants");

        await AssertProblem(response, HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Expired_token_returns_a_401_problem()
    {
        var token = CatalogApiFactory.CreateToken(["CUSTOMER"], expires: DateTime.UtcNow.AddMinutes(-10));

        var response = await factory.CreateClientWithToken(token).GetAsync("/restaurants");

        await AssertProblem(response, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Token_signed_with_another_key_returns_a_401_problem()
    {
        var otherKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes("une-autre-cle-que-celle-du-realm-goodfood"));
        var token = CatalogApiFactory.CreateToken(["CUSTOMER"], signingKey: otherKey);

        var response = await factory.CreateClientWithToken(token).GetAsync("/restaurants");

        await AssertProblem(response, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Token_from_another_issuer_returns_a_401_problem()
    {
        var token = CatalogApiFactory.CreateToken(["CUSTOMER"], issuer: "https://keycloak.test/realms/autre");

        var response = await factory.CreateClientWithToken(token).GetAsync("/restaurants");

        await AssertProblem(response, HttpStatusCode.Unauthorized);
    }

    // --- Santé ------------------------------------------------------------------------------

    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task Health_endpoints_answer_without_token(string path)
    {
        var response = await factory.CreateClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    private static async Task<ProblemDetails> AssertProblem(HttpResponseMessage response, HttpStatusCode expected)
    {
        Assert.Equal(expected, response.StatusCode);
        Assert.Equal(ProblemJson, response.Content.Headers.ContentType?.MediaType);

        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal((int)expected, problem.Status);
        return problem;
    }
}
