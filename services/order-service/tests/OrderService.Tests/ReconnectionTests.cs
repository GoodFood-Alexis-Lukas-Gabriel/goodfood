using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using OrderService.Api;
using OrderService.Messaging;
using RabbitMQ.Client;
using static OrderService.Tests.FakeCatalog;
using static OrderService.Tests.MessagingTests;
using static OrderService.Tests.OrderApiFactoryBase;

namespace OrderService.Tests;

/// <summary>
/// Reprise après une coupure de RabbitMQ, avec un vrai PostgreSQL et un vrai RabbitMQ (Docker
/// requis). Le broker n'est partagé avec aucune autre classe de tests : celle-ci l'arrête.
/// </summary>
[Trait("Category", "Integration")]
public class ReconnectionTests(MessagingFactory factory) : IClassFixture<MessagingFactory>
{
    // Laisse au publieur le temps d'essayer d'envoyer pendant la coupure.
    private static readonly TimeSpan OutageDuration = TimeSpan.FromSeconds(1);

    private async Task<Guid> PlaceOrderAsync()
    {
        var response = await factory.CreateClientFor(Alice, "CUSTOMER").PostAsJsonAsync("/orders", new
        {
            restaurantId = Lille,
            items = new[] { new { menuItemId = LilleBurger, quantity = 1 } },
            deliveryAddress = TestDelivery.CustomerAddressJson,
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<OrderResponse>())!.Id;
    }

    private Task WaitForOrderPlacedPublishedAsync(Guid orderId) =>
        EventuallyAsync(async () =>
        {
            await using var db = factory.NewDbContext();
            return await db.OutboxMessages.AnyAsync(m => m.OrderId == orderId && m.PublishedAt != null) ? "publié" : null;
        }, "OrderPlaced publié");

    /// <summary>PaymentAuthorized arrive par la file des événements, CancelOrder par celle des commandes.</summary>
    private async Task PayThenCancelAsync(Guid orderId)
    {
        await PublishAsync(PaymentAuthorized(orderId), RabbitMqTopology.EventsExchange, RabbitMqTopology.PaymentAuthorizedRoutingKey);
        await WaitForStatusAsync(orderId, "PAID");
        await PublishAsync(Command("CancelOrder", orderId, new { reason = "PAYMENT_FAILED" }), RabbitMqTopology.CommandsExchange, RabbitMqTopology.CancelOrderRoutingKey);
        await WaitForStatusAsync(orderId, "CANCELLED");
    }

    private async Task PublishAsync(MessageEnvelope envelope, string exchange, string routingKey) =>
        await factory.Channel.BasicPublishAsync(exchange, routingKey, mandatory: false, RabbitMqTopology.Properties(envelope), envelope.ToUtf8Bytes());

    private Task WaitForStatusAsync(Guid orderId, string status) =>
        EventuallyAsync(async () =>
        {
            var order = await factory.CreateClientFor(Alice, "CUSTOMER").GetFromJsonAsync<OrderResponse>($"/orders/{orderId}");
            return order!.Status == status ? status : null;
        }, $"commande en {status}");

    [Fact]
    public async Task After_a_broker_outage_order_sends_the_waiting_event_and_listens_to_both_queues_again()
    {
        // Order écoute déjà ses deux files avant la coupure : ce n'est pas son premier démarrage que le test regarde.
        var placedBefore = await PlaceOrderAsync();
        await WaitForOrderPlacedPublishedAsync(placedBefore);
        await PayThenCancelAsync(placedBefore);

        await factory.StopRabbitMqAsync();
        var placedDuringOutage = await PlaceOrderAsync();
        await Task.Delay(OutageDuration);
        await factory.StartRabbitMqAsync();

        await WaitForOrderPlacedPublishedAsync(placedDuringOutage);
        await PayThenCancelAsync(placedDuringOutage);
    }

    [Fact]
    public async Task A_broker_outage_while_messages_are_being_handled_leaves_no_queue_deaf_and_no_event_stuck()
    {
        // Le client annonce la coupure à un canal après l'autre, et attend chaque fois la fin du traitement
        // en cours. Un traitement retenu sur chaque file retarde donc l'annonce, quel que soit le premier canal.
        var beingHandled = await PlaceOrderAsync();
        await WaitForOrderPlacedPublishedAsync(beingHandled);
        var payment = PaymentAuthorized(beingHandled);
        var cancel = Command("CancelOrder", beingHandled, new { reason = "PAYMENT_FAILED" });
        factory.Faults[payment.EventId] = Fault.HeldUntilRemoved;
        factory.Faults[cancel.EventId] = Fault.HeldUntilRemoved;
        await PublishAsync(payment, RabbitMqTopology.EventsExchange, RabbitMqTopology.PaymentAuthorizedRoutingKey);
        await PublishAsync(cancel, RabbitMqTopology.CommandsExchange, RabbitMqTopology.CancelOrderRoutingKey);
        await EventuallyAsync(() => Task.FromResult(CallsFor(payment) == 1 && CallsFor(cancel) == 1 ? "en cours" : null), "un traitement en cours par file");

        await factory.StopRabbitMqAsync();
        var placedDuringOutage = await PlaceOrderAsync();
        await Task.Delay(OutageDuration);
        await factory.StartRabbitMqAsync();
        // Un message non acquitté est redonné : Order a ouvert sa nouvelle connexion avant la fin des traitements.
        await EventuallyAsync(() => Task.FromResult(CallsFor(payment) >= 2 || CallsFor(cancel) >= 2 ? "redonné" : null), "message redonné à Order");
        factory.Faults.Clear();

        await WaitForOrderPlacedPublishedAsync(placedDuringOutage);
        await PayThenCancelAsync(placedDuringOutage);
    }

    private int CallsFor(MessageEnvelope envelope) => factory.Calls.GetValueOrDefault(envelope.EventId);
}
