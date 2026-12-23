using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using SagaOrchestrator.Data;
using SagaOrchestrator.Domain;
using SagaOrchestrator.Messaging;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace SagaOrchestrator.Tests;

/// <summary>
/// La Saga complète, avec un vrai PostgreSQL et un vrai RabbitMQ (Docker requis). Le test joue
/// Order, Payment et Delivery : il publie leurs événements et reçoit les commandes de la Saga
/// dans sa propre file, liée aux routing keys des commandes.
/// </summary>
public class SagaMessagingFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    // Délais courts pour que les tests de délai durent quelques secondes.
    public static readonly TimeSpan StepTimeout = TimeSpan.FromSeconds(3);
    public const int MaxAttempts = 2;

    public static readonly string[] CommandRoutingKeys = ["payment.initiate", "delivery.create", "order.cancel", "order.complete"];

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder(PostgresSagaDatabase.PostgresImage).Build();

    // Même image que les tests d'Order (à aligner avec l'infra, GF-65).
    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder("rabbitmq:4-management-alpine").Build();

    /// <summary>Commandes reçues par le test, dans l'ordre d'arrivée.</summary>
    public ConcurrentQueue<(string RoutingKey, MessageEnvelope Envelope)> Received { get; } = new();

    public IConnection Connection { get; private set; } = null!;

    public IChannel Channel { get; private set; } = null!;

    public string CommandsQueue { get; private set; } = "";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Sagas", _postgres.GetConnectionString());
        builder.UseSetting("RabbitMq:Enabled", "true");
        builder.UseSetting("RabbitMq:Uri", _rabbit.GetConnectionString());
        builder.UseSetting("RabbitMq:RetryDelayMilliseconds", "200");
        builder.UseSetting("RabbitMq:OutboxPollMilliseconds", "100");
        builder.UseSetting("RabbitMq:ReconnectDelayMilliseconds", "500");
        builder.UseSetting("Saga:StepTimeout", StepTimeout.ToString());
        builder.UseSetting("Saga:MaxAttempts", MaxAttempts.ToString());
        builder.UseSetting("Saga:DeadlineCheckInterval", "00:00:00.200");
    }

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _rabbit.StartAsync());
        // Base migrée avant le démarrage du service, comme le ferait la commande « migrate ».
        await using (var db = NewDbContext())
        {
            await db.Database.MigrateAsync();
        }

        Connection = await new ConnectionFactory { Uri = new Uri(_rabbit.GetConnectionString()) }.CreateConnectionAsync();
        Channel = await Connection.CreateChannelAsync();
        await RabbitMqTopology.DeclareAsync(Channel, TimeSpan.FromMilliseconds(200), CancellationToken.None);

        CommandsQueue = (await Channel.QueueDeclareAsync(exclusive: true, autoDelete: true)).QueueName;
        foreach (var routingKey in CommandRoutingKeys)
        {
            await Channel.QueueBindAsync(CommandsQueue, RabbitMqTopology.CommandsExchange, routingKey);
        }

        var consumer = new AsyncEventingBasicConsumer(Channel);
        consumer.ReceivedAsync += (_, delivery) =>
        {
            Received.Enqueue((delivery.RoutingKey, MessageEnvelope.TryParse(delivery.Body.Span)!));
            return Task.CompletedTask;
        };
        await Channel.BasicConsumeAsync(CommandsQueue, autoAck: true, consumer);

        _ = Services; // Démarre la Saga : consommateur, publieur de l'outbox, relevé des délais.
    }

    public SagaDbContext NewDbContext()
    {
        var options = new DbContextOptionsBuilder<SagaDbContext>();
        SagaDatabase.Configure(options, _postgres.GetConnectionString());
        return new SagaDbContext(options.Options);
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await Channel.DisposeAsync();
        await Connection.DisposeAsync();
        await base.DisposeAsync();
        await _rabbit.DisposeAsync();
        await _postgres.DisposeAsync();
    }
}

[Trait("Category", "Integration")]
public class SagaMessagingTests(SagaMessagingFactory factory) : IClassFixture<SagaMessagingFactory>
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    private static async Task<T> EventuallyAsync<T>(Func<Task<T?>> probe, string what)
    {
        var deadline = DateTime.UtcNow + Timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (await probe() is { } value)
            {
                return value;
            }

            await Task.Delay(100);
        }

        throw new TimeoutException($"Délai dépassé : {what}");
    }

    private static MessageEnvelope Event(string type, Guid orderId, object payload, Guid? eventId = null, int version = 1, string correlationId = "parcours-saga") => new(
        eventId ?? Guid.NewGuid(), type, version, correlationId, orderId, DateTimeOffset.UtcNow,
        JsonSerializer.SerializeToElement(payload, MessageEnvelope.Json));

    private static MessageEnvelope OrderPlaced(Guid orderId, string correlationId = "parcours-saga", Guid? eventId = null) =>
        Event(SagaMessages.OrderPlaced, orderId, new
        {
            customerId = "6f1c2a9e-0b7d-4c55-9a51-3d2f8e7b1c40",
            restaurantId = "0b6f1c2a-0001-4000-8000-000000000001",
            restaurantName = "GoodFood Lille Centre",
            pickupAddress = new { street = "12 rue Faidherbe", city = "Lille" },
            deliveryAddress = new { street = "8 place du Théâtre", postalCode = "59800", city = "Lille", country = "FR" },
            totalAmount = 27.30m,
            currency = "EUR",
            items = new[] { new { menuItemId = Guid.NewGuid(), productName = "Burger classique", unitPrice = 11.90m, quantity = 2 } },
        }, eventId, correlationId: correlationId);

    private async Task PublishAsync(MessageEnvelope envelope, string routingKey) =>
        await factory.Channel.BasicPublishAsync(RabbitMqTopology.EventsExchange, routingKey, mandatory: false,
            RabbitMqTopology.Properties(envelope), envelope.ToUtf8Bytes());

    private List<MessageEnvelope> CommandsFor(Guid orderId, string eventType) =>
        factory.Received.Where(r => r.Envelope.OrderId == orderId && r.Envelope.EventType == eventType).Select(r => r.Envelope).ToList();

    /// <summary>Attend la n-ième commande de ce type pour cette commande.</summary>
    private Task<MessageEnvelope> CommandAsync(Guid orderId, string eventType, int count = 1) =>
        EventuallyAsync(() => Task.FromResult(CommandsFor(orderId, eventType) is { } found && found.Count >= count ? found[count - 1] : null),
            $"{eventType} n°{count} pour {orderId}");

    private async Task<OrderSaga?> SagaAsync(Guid orderId)
    {
        await using var db = factory.NewDbContext();
        return await db.Sagas.AsNoTracking().SingleOrDefaultAsync(s => s.OrderId == orderId);
    }

    private Task<OrderSaga> SagaInAsync(Guid orderId, SagaState state) =>
        EventuallyAsync(async () => await SagaAsync(orderId) is { } saga && saga.State == state ? saga : null, $"Saga {orderId} en {state}");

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

        await PublishAsync(OrderPlaced(orderId, "parcours-nominal"), "order.placed");
        var payment = await CommandAsync(orderId, SagaMessages.InitiatePayment);
        await PublishAsync(Event(SagaMessages.PaymentAuthorized, orderId, new { paymentId = Guid.NewGuid() }), "payment.authorized");
        var delivery = await CommandAsync(orderId, SagaMessages.CreateDelivery);
        await PublishAsync(Event(SagaMessages.DeliveryCreated, orderId, new { deliveryId = Guid.NewGuid() }), "delivery.created");
        await SagaInAsync(orderId, SagaState.InDelivery);
        await PublishAsync(Event(SagaMessages.DeliveryCompleted, orderId, new { deliveryId = Guid.NewGuid(), courierId = "demo-livreur" }), "delivery.completed");
        var complete = await CommandAsync(orderId, SagaMessages.CompleteOrder);

        Assert.Equal(27.30m, payment.Payload.GetProperty("amount").GetDecimal());
        Assert.Equal("8 place du Théâtre", delivery.Payload.GetProperty("deliveryAddress").GetProperty("street").GetString());
        Assert.False(delivery.Payload.GetProperty("pickupAddress").TryGetProperty("postalCode", out _));
        Assert.All([payment, delivery, complete], command => Assert.Equal("parcours-nominal", command.CorrelationId));
        Assert.Equal(SagaState.Completed, (await SagaAsync(orderId))!.State);
        Assert.Single(CommandsFor(orderId, SagaMessages.InitiatePayment));
        Assert.Single(CommandsFor(orderId, SagaMessages.CreateDelivery));
    }

    [Fact]
    public async Task A_refused_payment_cancels_the_order()
    {
        var orderId = Guid.NewGuid();
        await PublishAsync(OrderPlaced(orderId), "order.placed");
        await CommandAsync(orderId, SagaMessages.InitiatePayment);

        await PublishAsync(Event(SagaMessages.PaymentFailed, orderId, new { paymentId = Guid.NewGuid(), failure = "DECLINED", reason = "card_declined" }), "payment.failed");

        var cancel = await CommandAsync(orderId, SagaMessages.CancelOrder);
        Assert.Equal(SagaFailures.PaymentFailed, cancel.Payload.GetProperty("reason").GetString());
        Assert.Equal("DECLINED : card_declined", (await SagaInAsync(orderId, SagaState.Cancelled)).FailureDetail);
    }

    [Fact]
    public async Task A_silent_payment_is_asked_again_with_the_same_event_id_then_the_order_is_cancelled()
    {
        var orderId = Guid.NewGuid();

        await PublishAsync(OrderPlaced(orderId), "order.placed");
        var first = await CommandAsync(orderId, SagaMessages.InitiatePayment);
        var second = await CommandAsync(orderId, SagaMessages.InitiatePayment, count: 2);
        var cancel = await CommandAsync(orderId, SagaMessages.CancelOrder);

        Assert.Equal(first.EventId, second.EventId);
        Assert.Equal(SagaFailures.PaymentTimeout, cancel.Payload.GetProperty("reason").GetString());
        Assert.Equal(SagaMessagingFactory.MaxAttempts, CommandsFor(orderId, SagaMessages.InitiatePayment).Count);
    }

    [Fact]
    public async Task A_failed_delivery_leaves_the_order_to_a_person_without_cancelling_it()
    {
        var orderId = Guid.NewGuid();
        await PublishAsync(OrderPlaced(orderId), "order.placed");
        await CommandAsync(orderId, SagaMessages.InitiatePayment);
        await PublishAsync(Event(SagaMessages.PaymentAuthorized, orderId, new { paymentId = Guid.NewGuid() }), "payment.authorized");
        await CommandAsync(orderId, SagaMessages.CreateDelivery);

        await PublishAsync(Event(SagaMessages.DeliveryFailed, orderId, new { reason = "ADDRESS_OUT_OF_AREA" }), "delivery.failed");

        var saga = await SagaInAsync(orderId, SagaState.ManualIntervention);
        Assert.Equal((SagaFailures.DeliveryFailed, "ADDRESS_OUT_OF_AREA"), (saga.FailureReason, saga.FailureDetail));
        Assert.Empty(CommandsFor(orderId, SagaMessages.CancelOrder));
    }

    // --- Doublons -----------------------------------------------------------------------

    [Fact]
    public async Task A_payment_authorized_received_twice_asks_for_one_delivery()
    {
        var orderId = Guid.NewGuid();
        await PublishAsync(OrderPlaced(orderId), "order.placed");
        await CommandAsync(orderId, SagaMessages.InitiatePayment);
        var paymentId = Guid.NewGuid();

        // Payment a publié deux fois (reprise après un crash) : deux eventId, le même paiement.
        await PublishAsync(Event(SagaMessages.PaymentAuthorized, orderId, new { paymentId }), "payment.authorized");
        await PublishAsync(Event(SagaMessages.PaymentAuthorized, orderId, new { paymentId }), "payment.authorized");
        await CommandAsync(orderId, SagaMessages.CreateDelivery);
        await Task.Delay(TimeSpan.FromSeconds(1));

        Assert.Single(CommandsFor(orderId, SagaMessages.CreateDelivery));
    }

    [Fact]
    public async Task The_same_order_placed_received_twice_starts_one_saga_and_one_payment()
    {
        var orderId = Guid.NewGuid();
        var placed = OrderPlaced(orderId);

        await PublishAsync(placed, "order.placed");
        await PublishAsync(placed, "order.placed");
        await CommandAsync(orderId, SagaMessages.InitiatePayment);
        await Task.Delay(TimeSpan.FromSeconds(1));

        Assert.Single(CommandsFor(orderId, SagaMessages.InitiatePayment));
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
            await PublishAsync(OrderPlaced(orderId), "order.placed");
            await EventuallyAsync(async () =>
            {
                await using var db = factory.NewDbContext();
                return await db.OutboxMessages.AnyAsync(m => m.OrderId == orderId) ? "écrite" : null;
            }, "InitiatePayment dans l'outbox");
            // Plusieurs tours du publieur (100 ms) : le message est rendu par le broker à chaque fois.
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
        await CommandAsync(orderId, SagaMessages.InitiatePayment);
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

        await PublishAsync(envelope, "payment.authorized");

        var dead = await DeadLetterAsync(envelope.EventId.ToString());
        Assert.Contains("pas de Saga", Header(dead, RabbitMqTopology.ErrorHeader));
    }

    [Fact]
    public async Task An_unknown_version_goes_to_the_dead_letter_queue()
    {
        var envelope = Event(SagaMessages.PaymentAuthorized, Guid.NewGuid(), new { paymentId = Guid.NewGuid() }, version: 2);

        await PublishAsync(envelope, "payment.authorized");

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

        await PublishAsync(envelope, "order.placed");

        var dead = await DeadLetterAsync(envelope.EventId.ToString());
        Assert.Contains("deliveryAddress", Header(dead, RabbitMqTopology.ErrorHeader));
        Assert.Null(await SagaAsync(orderId));
    }
}
