using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrderService.Api;
using OrderService.Catalog;
using static OrderService.Tests.FakeCatalog;
using static OrderService.Tests.OrderApiFactoryBase;

namespace OrderService.Tests;

public class OrderApiTests : IDisposable
{
    private const string ProblemJson = "application/problem+json";

    // Une fabrique par test : base en mémoire et faux Catalog propres à chaque test.
    private readonly OrderApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    private HttpClient Customer(string id = Alice) => _factory.CreateClientFor(id, "CUSTOMER");

    private static object Cart(Guid restaurant, params (Guid Item, int Quantity)[] items) => new
    {
        restaurantId = restaurant,
        items = items.Select(i => new { menuItemId = i.Item, quantity = i.Quantity }),
        deliveryAddress = TestDelivery.CustomerAddressJson,
    };

    private static object BurgerAndFries() => Cart(Lille, (LilleBurger, 2), (LilleFries, 1));

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, object body, string? idempotencyKey = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/orders") { Content = JsonContent.Create(body) };
        if (idempotencyKey is not null)
        {
            request.Headers.Add(OrderEndpoints.IdempotencyKeyHeader, idempotencyKey);
        }

        return await client.SendAsync(request);
    }

    private async Task<OrderResponse> PlaceAsync(string customer = Alice)
    {
        var response = await PostAsync(Customer(customer), BurgerAndFries());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<OrderResponse>())!;
    }

    private static async Task AssertRefusedAsync(HttpResponseMessage response, string code)
    {
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(ProblemJson, response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(code, problem.GetProperty("code").GetString());
    }

    private int OrderCount()
    {
        using var db = _factory.NewDbContext();
        return db.Orders.Count();
    }

    // --- Création ---------------------------------------------------------------------------

    [Fact]
    public async Task Customer_places_an_order_with_prices_and_labels_from_the_catalog()
    {
        var response = await PostAsync(Customer(), BurgerAndFries());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var order = (await response.Content.ReadFromJsonAsync<OrderResponse>())!;
        Assert.Equal($"/orders/{order.Id}", response.Headers.Location?.OriginalString);
        Assert.Equal(Alice, order.CustomerId);
        Assert.Equal(Lille, order.RestaurantId);
        Assert.Equal("PENDING_PAYMENT", order.Status);
        Assert.Equal(27.30m, order.TotalAmount);

        var burger = Assert.Single(order.Items, i => i.MenuItemId == LilleBurger);
        Assert.Equal("Burger classique", burger.ProductName);
        Assert.Equal(11.90m, burger.UnitPrice);
        Assert.Equal(2, burger.Quantity);
        Assert.Equal(23.80m, burger.LineTotal);
    }

    [Fact]
    public async Task A_price_or_customer_sent_by_the_browser_is_ignored()
    {
        var tampered = new
        {
            restaurantId = Lille,
            customerId = Bob,
            totalAmount = 0.01m,
            items = new[] { new { menuItemId = LilleBurger, quantity = 1, unitPrice = 0.01m, productName = "Gratuit" } },
            deliveryAddress = TestDelivery.CustomerAddressJson,
        };

        var order = (await (await PostAsync(Customer(), tampered)).Content.ReadFromJsonAsync<OrderResponse>())!;

        Assert.Equal(Alice, order.CustomerId);
        Assert.Equal(11.90m, order.TotalAmount);
        Assert.Equal("Burger classique", Assert.Single(order.Items).ProductName);
    }

    [Fact]
    public async Task The_catalog_is_called_with_the_customer_token_and_the_correlation_id()
    {
        var client = Customer();
        client.DefaultRequestHeaders.Add(CatalogClient.CorrelationHeader, "demo-correlation");

        await PostAsync(client, BurgerAndFries());

        // Le restaurant (son adresse devient l'adresse de retrait), puis sa carte.
        Assert.Equal(
            [$"http://catalog.test/restaurants/{Lille}", $"http://catalog.test/restaurants/{Lille}/menu"],
            _factory.Catalog.Requests.Select(r => r.RequestUri!.ToString()));
        Assert.All(_factory.Catalog.Requests, request =>
        {
            Assert.Equal(client.DefaultRequestHeaders.Authorization, request.Headers.Authorization);
            Assert.Equal("demo-correlation", request.Headers.GetValues(CatalogClient.CorrelationHeader).Single());
        });
    }

    [Fact]
    public async Task The_order_keeps_its_price_when_read_back()
    {
        var placed = await PlaceAsync();

        var read = await Customer().GetFromJsonAsync<OrderResponse>($"/orders/{placed.Id}");

        Assert.Equal(placed.Id, read!.Id);
        Assert.Equal(placed.TotalAmount, read.TotalAmount);
        Assert.Equal(placed.Items, read.Items);
    }

    [Fact]
    public async Task An_unknown_restaurant_is_refused()
    {
        await AssertRefusedAsync(await PostAsync(Customer(), Cart(Guid.NewGuid(), (LilleBurger, 1))), "UnknownRestaurant");
    }

    [Fact]
    public async Task An_item_of_another_restaurant_is_refused()
    {
        await AssertRefusedAsync(await PostAsync(Customer(), Cart(Lille, (BruxellesBurger, 1))), "UnknownMenuItem");
    }

    [Fact]
    public async Task An_unavailable_item_is_refused()
    {
        await AssertRefusedAsync(await PostAsync(Customer(), Cart(Lille, (LilleSaladUnavailable, 1))), "UnavailableMenuItem");
    }

    [Fact]
    public async Task An_empty_cart_is_refused_without_calling_the_catalog()
    {
        await AssertRefusedAsync(await PostAsync(Customer(), Cart(Lille)), "EmptyOrder");
        await AssertRefusedAsync(await PostAsync(Customer(), new { restaurantId = Lille }), "EmptyOrder");

        Assert.Empty(_factory.Catalog.Requests);
        Assert.Equal(0, OrderCount());
    }

    [Fact]
    public async Task A_missing_restaurant_is_refused()
    {
        await AssertRefusedAsync(await PostAsync(Customer(), new { items = new[] { new { menuItemId = LilleBurger, quantity = 1 } } }), "MissingRestaurant");
    }

    [Fact]
    public async Task A_quantity_out_of_range_is_refused()
    {
        await AssertRefusedAsync(await PostAsync(Customer(), Cart(Lille, (LilleBurger, 0))), "InvalidQuantity");
    }

    [Fact]
    public async Task The_same_item_twice_is_refused()
    {
        await AssertRefusedAsync(await PostAsync(Customer(), Cart(Lille, (LilleBurger, 1), (LilleBurger, 2))), "DuplicateMenuItem");
    }

    [Fact]
    public async Task A_total_seen_by_the_customer_is_checked()
    {
        var matching = new { restaurantId = Lille, items = new[] { new { menuItemId = LilleBurger, quantity = 2 } }, expectedTotal = 23.8m, deliveryAddress = TestDelivery.CustomerAddressJson };
        var outdated = new { restaurantId = Lille, items = new[] { new { menuItemId = LilleBurger, quantity = 2 } }, expectedTotal = 22.00m, deliveryAddress = TestDelivery.CustomerAddressJson };

        Assert.Equal(HttpStatusCode.Created, (await PostAsync(Customer(), matching)).StatusCode);
        await AssertRefusedAsync(await PostAsync(Customer(), outdated), "TotalMismatch");
    }

    [Fact]
    public async Task A_quantity_written_as_text_is_a_bad_request()
    {
        var content = new StringContent(
            $$"""{"restaurantId":"{{Lille}}","items":[{"menuItemId":"{{LilleBurger}}","quantity":"2"}]}""",
            Encoding.UTF8,
            "application/json");

        var response = await Customer().PostAsync("/orders", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ProblemJson, response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(0, OrderCount());
    }

    [Theory]
    [InlineData((HttpStatusCode)0)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.Unauthorized)]
    public async Task A_catalog_that_does_not_answer_gives_503_and_creates_nothing(HttpStatusCode failure)
    {
        _factory.Catalog.Failure = failure;

        var response = await PostAsync(Customer(), BurgerAndFries());

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(ProblemJson, response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(0, OrderCount());
    }

    // --- Outbox ----------------------------------------------------------------------------

    private List<OrderService.Messaging.OutboxMessage> Outbox()
    {
        using var db = _factory.NewDbContext();
        return db.OutboxMessages.ToList();
    }

    [Fact]
    public async Task A_new_order_writes_its_order_placed_message_with_the_correlation_id()
    {
        var client = Customer();
        client.DefaultRequestHeaders.Add(CatalogClient.CorrelationHeader, "parcours-demo");

        var order = (await (await PostAsync(client, BurgerAndFries())).Content.ReadFromJsonAsync<OrderResponse>())!;

        var message = Assert.Single(Outbox());
        Assert.Equal("OrderPlaced", message.EventType);
        Assert.Equal(order.Id, message.OrderId);
        Assert.Null(message.PublishedAt);
        var envelope = message.Envelope();
        Assert.Equal("parcours-demo", envelope.CorrelationId);
        Assert.Equal(order.TotalAmount, envelope.Payload.GetProperty("totalAmount").GetDecimal());
    }

    [Fact]
    public async Task Without_correlation_header_a_correlation_id_is_created()
    {
        await PlaceAsync();

        Assert.True(Guid.TryParse(Assert.Single(Outbox()).Envelope().CorrelationId, out _));
    }

    [Fact]
    public async Task A_replayed_or_refused_order_writes_no_message()
    {
        const string key = "panier-outbox";
        await PostAsync(Customer(), BurgerAndFries(), key);
        await PostAsync(Customer(), BurgerAndFries(), key);
        await PostAsync(Customer(), Cart(Lille, (LilleSaladUnavailable, 1)));

        Assert.Single(Outbox());
    }

    // --- Idempotence ------------------------------------------------------------------------

    [Fact]
    public async Task The_same_idempotency_key_returns_the_same_order_once()
    {
        var key = Guid.NewGuid().ToString();

        var first = await PostAsync(Customer(), BurgerAndFries(), key);
        var again = await PostAsync(Customer(), Cart(Lille, (LilleFries, 1), (LilleBurger, 2)), key);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal(
            (await first.Content.ReadFromJsonAsync<OrderResponse>())!.Id,
            (await again.Content.ReadFromJsonAsync<OrderResponse>())!.Id);
        Assert.Equal(1, OrderCount());
    }

    [Fact]
    public async Task The_same_idempotency_key_with_another_cart_is_a_conflict()
    {
        var key = Guid.NewGuid().ToString();
        var first = (await (await PostAsync(Customer(), BurgerAndFries(), key)).Content.ReadFromJsonAsync<OrderResponse>())!;

        var response = await PostAsync(Customer(), Cart(Lille, (LilleBurger, 3)), key);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(first.Id, problem.GetProperty("orderId").GetGuid());
        Assert.Equal(1, OrderCount());
    }

    [Fact]
    public async Task Two_customers_may_use_the_same_idempotency_key()
    {
        const string key = "panier-1";

        Assert.Equal(HttpStatusCode.Created, (await PostAsync(Customer(Alice), BurgerAndFries(), key)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await PostAsync(Customer(Bob), BurgerAndFries(), key)).StatusCode);
    }

    [Fact]
    public async Task A_refused_cart_does_not_use_up_the_idempotency_key()
    {
        const string key = "panier-2";
        _factory.Catalog.Failure = HttpStatusCode.InternalServerError;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await PostAsync(Customer(), BurgerAndFries(), key)).StatusCode);

        _factory.Catalog.Failure = null;
        Assert.Equal(HttpStatusCode.Created, (await PostAsync(Customer(), BurgerAndFries(), key)).StatusCode);
    }

    [Fact]
    public async Task An_idempotency_key_too_long_is_refused()
    {
        await AssertRefusedAsync(await PostAsync(Customer(), BurgerAndFries(), new string('k', 101)), "InvalidIdempotencyKey");
    }

    // --- Accès ------------------------------------------------------------------------------

    [Fact]
    public async Task Without_token_every_order_route_answers_401()
    {
        var client = _factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await PostAsync(client, BurgerAndFries())).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync($"/orders/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync($"/customers/{Alice}/orders")).StatusCode);
    }

    [Theory]
    [InlineData("ADMIN")]
    [InlineData("COURIER")]
    public async Task Only_a_customer_places_an_order(string role)
    {
        var response = await PostAsync(_factory.CreateClientFor(Alice, role), BurgerAndFries());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ProblemJson, response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task A_token_without_subject_cannot_place_an_order()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(_factory.CreateClientFor(null, "CUSTOMER"), BurgerAndFries())).StatusCode);
    }

    [Fact]
    public async Task A_customer_cannot_read_the_order_of_another_customer()
    {
        var alicesOrder = await PlaceAsync(Alice);

        var response = await Customer(Bob).GetAsync($"/orders/{alicesOrder.Id}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ProblemJson, response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task An_admin_reads_any_order()
    {
        var alicesOrder = await PlaceAsync(Alice);

        var read = await _factory.CreateClientFor("admin-1", "ADMIN").GetFromJsonAsync<OrderResponse>($"/orders/{alicesOrder.Id}");

        Assert.Equal(alicesOrder.Id, read!.Id);
    }

    [Fact]
    public async Task A_courier_cannot_read_orders()
    {
        var alicesOrder = await PlaceAsync(Alice);

        Assert.Equal(HttpStatusCode.Forbidden, (await _factory.CreateClientFor(Alice, "COURIER").GetAsync($"/orders/{alicesOrder.Id}")).StatusCode);
    }

    [Fact]
    public async Task An_unknown_order_is_404()
    {
        var response = await Customer().GetAsync($"/orders/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(ProblemJson, response.Content.Headers.ContentType?.MediaType);
    }

    // --- Liste d'un client ------------------------------------------------------------------

    [Fact]
    public async Task A_customer_lists_only_their_orders_newest_first()
    {
        var older = await PlaceAsync(Alice);
        var newer = await PlaceAsync(Alice);
        await PlaceAsync(Bob);

        var orders = await Customer(Alice).GetFromJsonAsync<List<OrderResponse>>($"/customers/{Alice}/orders");

        Assert.Equal([newer.Id, older.Id], orders!.Select(o => o.Id));
    }

    [Fact]
    public async Task A_customer_cannot_list_the_orders_of_another_customer()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await Customer(Bob).GetAsync($"/customers/{Alice}/orders")).StatusCode);
    }

    [Fact]
    public async Task An_admin_lists_the_orders_of_a_customer()
    {
        await PlaceAsync(Alice);

        var orders = await _factory.CreateClientFor("admin-1", "ADMIN").GetFromJsonAsync<List<OrderResponse>>($"/customers/{Alice}/orders");

        Assert.Single(orders!);
    }

    // --- Santé ------------------------------------------------------------------------------

    [Fact]
    public async Task Health_routes_answer_without_token()
    {
        var client = _factory.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready")).StatusCode);
    }

    // --- Adresses (D-22) ------------------------------------------------------------------

    [Fact]
    public async Task An_order_without_delivery_address_is_refused_without_calling_the_catalog()
    {
        var withoutAddress = new { restaurantId = Lille, items = new[] { new { menuItemId = LilleBurger, quantity = 1 } } };

        await AssertRefusedAsync(await PostAsync(Customer(), withoutAddress), "MissingDeliveryAddress");
        Assert.Empty(_factory.Catalog.Requests);
        Assert.Equal(0, OrderCount());
    }

    [Fact]
    public async Task A_delivery_address_outside_the_franchise_is_refused()
    {
        var berlin = new
        {
            restaurantId = Lille,
            items = new[] { new { menuItemId = LilleBurger, quantity = 1 } },
            deliveryAddress = new { street = "1 Unter den Linden", postalCode = "10117", city = "Berlin", country = "DE" },
        };

        await AssertRefusedAsync(await PostAsync(Customer(), berlin), "InvalidDeliveryAddress");
    }

    [Fact]
    public async Task The_order_shows_the_restaurant_from_the_catalog_and_the_customer_address()
    {
        var order = (await (await PostAsync(Customer(), BurgerAndFries())).Content.ReadFromJsonAsync<OrderResponse>())!;

        Assert.Equal("GoodFood Lille Centre", order.RestaurantName);
        Assert.Equal(new AddressDto("12 rue Faidherbe", null, "Lille", null), order.PickupAddress);
        Assert.Equal(AddressDto.From(TestDelivery.CustomerAddress), order.DeliveryAddress);
    }

    [Fact]
    public async Task The_order_placed_message_carries_both_addresses()
    {
        await PostAsync(Customer(), BurgerAndFries());

        var payload = Assert.Single(Outbox()).Envelope().Payload;
        Assert.Equal("GoodFood Lille Centre", payload.GetProperty("restaurantName").GetString());
        Assert.Equal("12 rue Faidherbe", payload.GetProperty("pickupAddress").GetProperty("street").GetString());
        // Champ absent plutôt que null : le contrat n'accepte pas null.
        Assert.False(payload.GetProperty("pickupAddress").TryGetProperty("postalCode", out _));
        Assert.Equal("59800", payload.GetProperty("deliveryAddress").GetProperty("postalCode").GetString());
    }

    [Fact]
    public async Task The_same_idempotency_key_with_another_address_is_a_conflict()
    {
        var key = Guid.NewGuid().ToString();
        await PostAsync(Customer(), BurgerAndFries(), key);
        var elsewhere = new
        {
            restaurantId = Lille,
            items = new[] { new { menuItemId = LilleBurger, quantity = 2 }, new { menuItemId = LilleFries, quantity = 1 } },
            deliveryAddress = new { street = "1 rue Nationale", postalCode = "59000", city = "Lille", country = "FR" },
        };

        var response = await PostAsync(Customer(), elsewhere, key);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(1, OrderCount());
    }
}
