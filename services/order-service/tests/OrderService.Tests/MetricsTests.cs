using System.Net;
using System.Net.Http.Json;
using OrderService.Observability;
using static OrderService.Tests.FakeCatalog;

namespace OrderService.Tests;

public class MetricsTests : IDisposable
{
    private readonly OrderApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Metrics_are_served_in_prometheus_format_on_the_management_port()
    {
        // Une commande, pour que les compteurs HTTP et métier aient une valeur.
        var created = await _factory.CreateClientFor(OrderApiFactoryBase.Alice, "CUSTOMER").PostAsJsonAsync("/orders", new
        {
            restaurantId = Lille,
            items = new[] { new { menuItemId = LilleBurger, quantity = 1 } },
            deliveryAddress = TestDelivery.CustomerAddressJson,
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var response = await _factory.CreateManagementClient(OrderMetrics.DefaultPort).GetAsync(OrderMetrics.Path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/plain", response.Content.Headers.ContentType?.MediaType);
        var metrics = await response.Content.ReadAsStringAsync();
        Assert.Contains("http_server_request_duration_seconds", metrics);
        Assert.Contains("http_route=\"/orders/\"", metrics);
        Assert.Contains("goodfood_orders_placed", metrics);
    }

    [Fact]
    public async Task Metrics_are_not_served_on_the_api_port()
    {
        // Le client par défaut joint le port 80 du serveur de test : c'est le port de l'API.
        var response = await _factory.CreateClient().GetAsync(OrderMetrics.Path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
