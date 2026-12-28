using System.Collections.Concurrent;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;
using SagaOrchestrator.Domain;
using SagaOrchestrator.Messaging;
using SagaOrchestrator.Observability;

using static SagaOrchestrator.Tests.SagaScenario;

namespace SagaOrchestrator.Tests;

/// <summary>
/// La Saga complète, un seul pod, avec un vrai PostgreSQL et un vrai RabbitMQ (Docker requis).
/// </summary>
public class SagaMessagingFactory : SagaTestBroker
{
    public SagaPod Pod { get; private set; } = null!;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        Pod = new SagaPod(this).Start();
    }

    public override async Task DisposeAsync()
    {
        await Pod.DisposeAsync();
        await base.DisposeAsync();
    }
}

[Trait("Category", "Integration")]
public class SagaMessagingTests(SagaMessagingFactory factory) : IClassFixture<SagaMessagingFactory>
{
    private static readonly ConcurrentDictionary<string, BasicGetResult> DeadLetters = new();

    private async Task<BasicGetResult> DeadLetterAsync(string messageId) =>
        await EventuallyAsync(async () =>
        {
            while (await factory.Channel.BasicGetAsync(RabbitMqTopology.DeadLetterQueue, autoAck: true) is { } message)
            {
                DeadLetters[message.BasicProperties.MessageId ?? Guid.NewGuid().ToString()] = message;
            }

            return DeadLetters.TryGetValue(messageId, out var found) ? found : null;
        }, $"message {messageId} en DLQ");

    private static string Header(BasicGetResult message, string name) => message.BasicProperties.Headers![name] switch
    {
        byte[] bytes => Encoding.UTF8.GetString(bytes),
        var other => other?.ToString() ?? "",
    };

    // --- Flux nominal et compensations --------------------------------------------------

    [Fact]
    public async Task The_nominal_flow_sends_each_command_once_and_completes_the_order()
    {
        var orderId = Guid.NewGuid();

        await factory.PublishAsync(OrderPlaced(orderId, "parcours-nominal"), "order.placed");
        var payment = await factory.CommandAsync(orderId, SagaMessages.InitiatePayment);
        await factory.PublishAsync(Event(SagaMessages.PaymentAuthorized, orderId, new { paymentId = Guid.NewGuid() }), "payment.authorized");
        var delivery = await factory.CommandAsync(orderId, SagaMessages.CreateDelivery);
        await factory.PublishAsync(Event(SagaMessages.DeliveryCreated, orderId, new { deliveryId = Guid.NewGuid() }), "delivery.created");
        await factory.SagaInAsync(orderId, SagaState.InDelivery);
        await factory.PublishAsync(Event(SagaMessages.DeliveryCompleted, orderId, new { deliveryId = Guid.NewGuid(), courierId = "demo-livreur" }), "delivery.completed");
        var complete = await factory.CommandAsync(orderId, SagaMessages.CompleteOrder);

        Assert.Equal(27.30m, payment.Payload.GetProperty("amount").GetDecimal());
        Assert.Equal("8 place du Théâtre", delivery.Payload.GetProperty("deliveryAddress").GetProperty("street").GetString());
        Assert.False(delivery.Payload.GetProperty("pickupAddress").TryGetProperty("postalCode", out _));
        Assert.All([payment, delivery, complete], command => Assert.Equal("parcours-nominal", command.CorrelationId));
        Assert.Equal(SagaState.Completed, (await factory.SagaAsync(orderId))!.State);
        Assert.Single(factory.CommandsFor(orderId, SagaMessages.InitiatePayment));
        Assert.Single(factory.CommandsFor(orderId, SagaMessages.CreateDelivery));
    }

    [Fact]
    public async Task A_refused_payment_cancels_the_order()
    {
        var orderId = Guid.NewGuid();
        await factory.PublishAsync(OrderPlaced(orderId), "order.placed");
        await factory.CommandAsync(orderId, SagaMessages.InitiatePayment);

        await factory.PublishAsync(Event(SagaMessages.PaymentFailed, orderId, new { paymentId = Guid.NewGuid(), failure = "DECLINED", reason = "card_declined" }), "payment.failed");

        var cancel = await factory.CommandAsync(orderId, SagaMessages.CancelOrder);
        Assert.Equal(SagaFailures.PaymentFailed, cancel.Payload.GetProperty("reason").GetString());
        Assert.Equal("DECLINED : card_declined", (await factory.SagaInAsync(orderId, SagaState.Cancelled)).FailureDetail);
    }

    [Fact]
    public async Task A_silent_payment_is_asked_again_with_the_same_event_id_then_the_order_is_cancelled()
    {
        var orderId = Guid.NewGuid();

        await factory.PublishAsync(OrderPlaced(orderId), "order.placed");
        var first = await factory.CommandAsync(orderId, SagaMessages.InitiatePayment);
        var second = await factory.CommandAsync(orderId, SagaMessages.InitiatePayment, count: 2);
        var cancel = await factory.CommandAsync(orderId, SagaMessages.CancelOrder);

        Assert.Equal(first.EventId, second.EventId);
        Assert.Equal(SagaFailures.PaymentTimeout, cancel.Payload.GetProperty("reason").GetString());
        Assert.Equal(SagaPod.MaxAttempts, factory.CommandsFor(orderId, SagaMessages.InitiatePayment).Count);
    }

    [Fact]
    public async Task A_failed_delivery_leaves_the_order_to_a_person_without_cancelling_it()
    {
        var orderId = Guid.NewGuid();
        await factory.PublishAsync(OrderPlaced(orderId), "order.placed");
        await factory.CommandAsync(orderId, SagaMessages.InitiatePayment);
        await factory.PublishAsync(Event(SagaMessages.PaymentAuthorized, orderId, new { paymentId = Guid.NewGuid() }), "payment.authorized");
        await factory.CommandAsync(orderId, SagaMessages.CreateDelivery);

        await factory.PublishAsync(Event(SagaMessages.DeliveryFailed, orderId, new { reason = "ADDRESS_OUT_OF_AREA" }), "delivery.failed");

        var saga = await factory.SagaInAsync(orderId, SagaState.ManualIntervention);
        Assert.Equal((SagaFailures.DeliveryFailed, "ADDRESS_OUT_OF_AREA"), (saga.FailureReason, saga.FailureDetail));
        Assert.Empty(factory.CommandsFor(orderId, SagaMessages.CancelOrder));
    }

    // --- Doublons -----------------------------------------------------------------------

    [Fact]
    public async Task A_payment_authorized_received_twice_asks_for_one_delivery()
    {
        var orderId = Guid.NewGuid();
        await factory.PublishAsync(OrderPlaced(orderId), "order.placed");
        await factory.CommandAsync(orderId, SagaMessages.InitiatePayment);
        var paymentId = Guid.NewGuid();

        // Payment a publié deux fois (reprise après un crash) : deux eventId, le même paiement.
        await factory.PublishAsync(Event(SagaMessages.PaymentAuthorized, orderId, new { paymentId }), "payment.authorized");
        await factory.PublishAsync(Event(SagaMessages.PaymentAuthorized, orderId, new { paymentId }), "payment.authorized");
        await factory.CommandAsync(orderId, SagaMessages.CreateDelivery);
        await Task.Delay(TimeSpan.FromSeconds(1));

        Assert.Single(factory.CommandsFor(orderId, SagaMessages.CreateDelivery));
    }

    [Fact]
    public async Task The_same_order_placed_received_twice_starts_one_saga_and_one_payment()
    {
        var orderId = Guid.NewGuid();
        var placed = OrderPlaced(orderId);

        await factory.PublishAsync(placed, "order.placed");
        await factory.PublishAsync(placed, "order.placed");
        await factory.CommandAsync(orderId, SagaMessages.InitiatePayment);
        await Task.Delay(TimeSpan.FromSeconds(1));

        Assert.Single(factory.CommandsFor(orderId, SagaMessages.InitiatePayment));
    }

    // --- Commande sans destinataire -----------------------------------------------------

    [Fact]
    public async Task A_command_without_a_listening_queue_waits_in_the_outbox_instead_of_being_lost()
    {
        // Payment n'a pas encore déclaré sa file : personne n'écoute payment.initiate.
        await factory.Channel.QueueUnbindAsync(factory.CommandsQueue, RabbitMqTopology.CommandsExchange, "payment.initiate");
        var orderId = Guid.NewGuid();
        try
        {
            await factory.PublishAsync(OrderPlaced(orderId), "order.placed");
            await EventuallyAsync(async () =>
            {
                await using var db = factory.NewDbContext();
                return await db.OutboxMessages.AnyAsync(m => m.OrderId == orderId) ? "écrite" : null;
            }, "InitiatePayment dans l'outbox");
            // Plusieurs passages du publieur (100 ms) : le message est rendu par le broker à chaque fois.
            await Task.Delay(TimeSpan.FromSeconds(1));

            await using (var db = factory.NewDbContext())
            {
                Assert.True(await db.OutboxMessages.AnyAsync(m => m.OrderId == orderId && m.PublishedAt == null));
            }
        }
        finally
        {
            await factory.Channel.QueueBindAsync(factory.CommandsQueue, RabbitMqTopology.CommandsExchange, "payment.initiate");
        }

        // Payment arrive : la commande part.
        await factory.CommandAsync(orderId, SagaMessages.InitiatePayment);
    }

    [Fact]
    public async Task Commands_waiting_for_an_absent_service_do_not_hold_back_the_others()
    {
        await WithoutDeliveryAsync(async () =>
        {
            await PaidOrdersWaitingForDeliveryAsync();
            var newOrder = Guid.NewGuid();

            await factory.PublishAsync(OrderPlaced(newOrder), "order.placed");

            await factory.CommandAsync(newOrder, SagaMessages.InitiatePayment);
        });
    }

    [Fact]
    public async Task Commands_waiting_for_an_absent_service_are_sent_once_it_declares_its_queue()
    {
        List<Guid> paidOrders = [];
        await WithoutDeliveryAsync(async () => paidOrders = await PaidOrdersWaitingForDeliveryAsync());

        foreach (var orderId in paidOrders)
        {
            await factory.CommandAsync(orderId, SagaMessages.CreateDelivery);
        }
    }

    /// <summary>Joue un scénario pendant que Delivery n'est pas installé : personne n'écoute delivery.create.</summary>
    private async Task WithoutDeliveryAsync(Func<Task> scenario)
    {
        await factory.Channel.QueueUnbindAsync(factory.CommandsQueue, RabbitMqTopology.CommandsExchange, "delivery.create");
        try
        {
            await scenario();
        }
        finally
        {
            await factory.Channel.QueueBindAsync(factory.CommandsQueue, RabbitMqTopology.CommandsExchange, "delivery.create");
        }
    }

    /// <summary>Assez de commandes payées pour remplir plus d'un lot du publieur avec leurs CreateDelivery.</summary>
    private async Task<List<Guid>> PaidOrdersWaitingForDeliveryAsync()
    {
        var paidOrders = Enumerable.Range(0, OutboxPublisher.BatchSize + 1).Select(_ => Guid.NewGuid()).ToList();
        foreach (var orderId in paidOrders)
        {
            await factory.PublishAsync(OrderPlaced(orderId), "order.placed");
            await factory.PublishAsync(PaymentAuthorized(orderId), "payment.authorized");
        }

        await EventuallyAsync(async () =>
        {
            await using var db = factory.NewDbContext();
            var waitingOrders = await db.OutboxMessages
                .Where(m => paidOrders.Contains(m.OrderId) && m.EventType == SagaMessages.CreateDelivery && m.PublishedAt == null)
                .Select(m => m.OrderId)
                .Distinct()
                .CountAsync();
            return waitingOrders == paidOrders.Count ? "en attente" : null;
        }, "CreateDelivery de chaque commande dans l'outbox");
        return paidOrders;
    }

    // --- Métriques ---------------------------------------------------------------------

    [Fact]
    public async Task Metrics_count_transitions_and_messages_on_the_management_port()
    {
        var orderId = Guid.NewGuid();
        await factory.PublishAsync(OrderPlaced(orderId), "order.placed");
        await factory.CommandAsync(orderId, SagaMessages.InitiatePayment);
        await factory.PublishAsync(Event(SagaMessages.PaymentFailed, orderId, new { paymentId = Guid.NewGuid(), failure = "DECLINED", reason = "card_declined" }), "payment.failed");
        await factory.CommandAsync(orderId, SagaMessages.CancelOrder);

        var managementClient = factory.Pod.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri($"http://localhost:{SagaMetrics.DefaultPort}") });
        var response = await managementClient.GetAsync(SagaMetrics.Path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/plain", response.Content.Headers.ContentType?.MediaType);
        var metrics = await response.Content.ReadAsStringAsync();
        Assert.Contains("goodfood_saga_transitions", metrics);
        Assert.Contains("state=\"CANCELLED\"", metrics);
        Assert.Contains("goodfood_messages_handled", metrics);
        Assert.Contains("goodfood_messages_published", metrics);
        Assert.Contains("event_type=\"CancelOrder\"", metrics);
    }

    [Fact]
    public async Task Metrics_are_not_served_on_the_health_port()
    {
        // Le client par défaut joint le port 80 du serveur de test : c'est le port des sondes.
        var response = await factory.Pod.CreateClient().GetAsync(SagaMetrics.Path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // --- Messages non traitables --------------------------------------------------------

    [Fact]
    public async Task An_unreadable_message_goes_to_the_dead_letter_queue()
    {
        var messageId = Guid.NewGuid().ToString();
        var properties = new BasicProperties { MessageId = messageId, ContentType = "application/json" };

        await factory.Channel.BasicPublishAsync(RabbitMqTopology.EventsExchange, "payment.authorized", mandatory: false, properties, "pas du JSON"u8.ToArray());

        var dead = await DeadLetterAsync(messageId);
        Assert.Contains("illisible", Header(dead, RabbitMqTopology.ErrorHeader));
    }

    [Fact]
    public async Task An_event_for_an_order_without_saga_goes_to_the_dead_letter_queue()
    {
        var envelope = Event(SagaMessages.PaymentAuthorized, Guid.NewGuid(), new { paymentId = Guid.NewGuid() });

        await factory.PublishAsync(envelope, "payment.authorized");

        var dead = await DeadLetterAsync(envelope.EventId.ToString());
        Assert.Contains("pas de Saga", Header(dead, RabbitMqTopology.ErrorHeader));
    }

    [Fact]
    public async Task An_unknown_version_goes_to_the_dead_letter_queue()
    {
        var envelope = Event(SagaMessages.PaymentAuthorized, Guid.NewGuid(), new { paymentId = Guid.NewGuid() }, version: 2);

        await factory.PublishAsync(envelope, "payment.authorized");

        var dead = await DeadLetterAsync(envelope.EventId.ToString());
        Assert.Contains("Version 2", Header(dead, RabbitMqTopology.ErrorHeader));
    }

    [Fact]
    public async Task An_order_placed_without_delivery_address_goes_to_the_dead_letter_queue()
    {
        var orderId = Guid.NewGuid();
        var envelope = Event(SagaMessages.OrderPlaced, orderId, new
        {
            customerId = "6f1c2a9e-0b7d-4c55-9a51-3d2f8e7b1c40",
            restaurantId = Guid.NewGuid(),
            restaurantName = "GoodFood Lille Centre",
            pickupAddress = new { street = "12 rue Faidherbe", city = "Lille" },
            totalAmount = 27.30m,
            currency = "EUR",
        });

        await factory.PublishAsync(envelope, "order.placed");

        var dead = await DeadLetterAsync(envelope.EventId.ToString());
        Assert.Contains("deliveryAddress", Header(dead, RabbitMqTopology.ErrorHeader));
        Assert.Null(await factory.SagaAsync(orderId));
    }
}
