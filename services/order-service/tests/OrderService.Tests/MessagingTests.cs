using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrderService.Api;
using OrderService.Data;
using OrderService.Domain;
using OrderService.Messaging;
using RabbitMQ.Client;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using static OrderService.Tests.FakeCatalog;
using static OrderService.Tests.OrderApiFactoryBase;

namespace OrderService.Tests;

/// <summary>Panne simulée du traitement d'un message, choisie par eventId.</summary>
public enum Fault
{
    /// <summary>Le message est traité, puis le consommateur « tombe » avant l'accusé : il sera revu.</summary>
    CrashAfterHandlingOnce,

    /// <summary>Erreur passagère à chaque essai (base injoignable…).</summary>
    AlwaysFail,

    /// <summary>Le traitement dure jusqu'à ce que le test retire la panne (base lente…).</summary>
    HeldUntilRemoved,
}

/// <summary>Enveloppe le vrai traitement pour y injecter des pannes, message par message.</summary>
public class FaultyHandler(OrderMessageHandler real, ConcurrentDictionary<Guid, Fault> faults, ConcurrentDictionary<Guid, int> calls)
    : IOrderMessageHandler
{
    public async Task<HandlingOutcome> HandleAsync(MessageEnvelope envelope, CancellationToken cancellationToken)
    {
        calls.AddOrUpdate(envelope.EventId, 1, (_, n) => n + 1);
        while (faults.TryGetValue(envelope.EventId, out var current) && current == Fault.HeldUntilRemoved)
        {
            await Task.Delay(50, cancellationToken);
        }

        faults.TryGetValue(envelope.EventId, out var fault);
        if (faults.ContainsKey(envelope.EventId) && fault == Fault.AlwaysFail)
        {
            throw new TimeoutException("Base injoignable (simulée).");
        }

        var outcome = await real.HandleAsync(envelope, cancellationToken);
        if (faults.TryRemove(new KeyValuePair<Guid, Fault>(envelope.EventId, Fault.CrashAfterHandlingOnce)))
        {
            throw new IOException("Arrêt du consommateur avant l'accusé (simulé).");
        }

        return outcome;
    }
}

/// <summary>Order Service complet : vrai PostgreSQL et vrai RabbitMQ (Docker requis), Catalog simulé.</summary>
public class MessagingFactory : OrderApiFactoryBase, IAsyncLifetime
{
    public static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(200);

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder(PostgresOrderDatabase.PostgresImage).Build();

    // Même version majeure que celle à déployer (à aligner avec l'infra, GF-65).
    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder("rabbitmq:4-management-alpine").Build();

    public ConcurrentDictionary<Guid, Fault> Faults { get; } = new();

    public ConcurrentDictionary<Guid, int> Calls { get; } = new();

    protected override string ConnectionString => _postgres.GetConnectionString();

    protected override bool RabbitMqEnabled => true;

    protected override string? RabbitMqUri => _rabbit.GetConnectionString();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("RabbitMq:RetryDelayMilliseconds", ((int)RetryDelay.TotalMilliseconds).ToString());
        builder.UseSetting("RabbitMq:OutboxPollMilliseconds", "100");
        builder.UseSetting("RabbitMq:ReconnectDelayMilliseconds", "500");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IOrderMessageHandler>();
            services.AddScoped<OrderMessageHandler>();
            services.AddScoped<IOrderMessageHandler>(sp => new FaultyHandler(sp.GetRequiredService<OrderMessageHandler>(), Faults, Calls));
        });
    }

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _rabbit.StartAsync());
        using (var scope = Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<OrderDbContext>().Database.MigrateAsync();
        }

        Connection = await new ConnectionFactory { Uri = new Uri(_rabbit.GetConnectionString()) }.CreateConnectionAsync();
        Channel = await Connection.CreateChannelAsync();
        await RabbitMqTopology.DeclareAsync(Channel, RetryDelay, CancellationToken.None);
    }

    /// <summary>Connexion du test lui-même, qui joue le rôle de la Saga, de Payment et de Delivery.</summary>
    public IConnection Connection { get; private set; } = null!;

    public IChannel Channel { get; private set; } = null!;

    public OrderDbContext NewDbContext() => Services.CreateScope().ServiceProvider.GetRequiredService<OrderDbContext>();

    /// <summary>Coupe RabbitMQ sans arrêter son conteneur, qui changerait de port en repartant.</summary>
    public Task StopRabbitMqAsync() => RabbitMqCtlAsync("stop_app");

    /// <summary>Relance RabbitMQ et attend la connexion du test, que le client rétablit seul.</summary>
    public async Task StartRabbitMqAsync()
    {
        await RabbitMqCtlAsync("start_app");
        await MessagingTests.EventuallyAsync(() => Task.FromResult(Channel.IsOpen ? "ouvert" : null), "canal du test rétabli");
    }

    private async Task RabbitMqCtlAsync(string command)
    {
        var result = await _rabbit.ExecAsync(["rabbitmqctl", command]);
        Assert.True(result.ExitCode == 0, $"rabbitmqctl {command} : {result.Stderr}");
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
public class MessagingTests(MessagingFactory factory) : IClassFixture<MessagingFactory>
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    internal static async Task<T> EventuallyAsync<T>(Func<Task<T?>> probe, string what)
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

    private async Task<OrderResponse> PlaceOrderAsync(string correlationId)
    {
        var client = factory.CreateClientFor(Alice, "CUSTOMER");
        client.DefaultRequestHeaders.Add("X-Correlation-Id", correlationId);
        var response = await client.PostAsJsonAsync("/orders", new
        {
            restaurantId = Lille,
            items = new[] { new { menuItemId = LilleBurger, quantity = 2 }, new { menuItemId = LilleFries, quantity = 1 } },
            deliveryAddress = TestDelivery.CustomerAddressJson,
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<OrderResponse>())!;
    }

    internal static MessageEnvelope Command(string type, Guid orderId, object payload, Guid? eventId = null, int version = 1) => new(
        eventId ?? Guid.NewGuid(), type, version, "saga-parcours", orderId, DateTimeOffset.UtcNow,
        JsonSerializer.SerializeToElement(payload, MessageEnvelope.Json));

    private Task SendAsync(MessageEnvelope envelope, string routingKey) =>
        SendRawAsync(envelope.ToUtf8Bytes(), routingKey, RabbitMqTopology.Properties(envelope));

    private async Task SendRawAsync(byte[] body, string routingKey, BasicProperties properties, string exchange = RabbitMqTopology.CommandsExchange) =>
        await factory.Channel.BasicPublishAsync(exchange, routingKey, mandatory: false, properties, body);

    /// <summary>Publie un événement comme Payment ou Delivery : sur goodfood.events.</summary>
    private Task PublishEventAsync(MessageEnvelope envelope, string routingKey) =>
        SendRawAsync(envelope.ToUtf8Bytes(), routingKey, RabbitMqTopology.Properties(envelope), RabbitMqTopology.EventsExchange);

    internal static MessageEnvelope PaymentAuthorized(Guid orderId) =>
        Command("PaymentAuthorized", orderId, new { paymentId = Guid.NewGuid() });

    private static MessageEnvelope DeliveryCreated(Guid orderId) =>
        Command("DeliveryCreated", orderId, new { deliveryId = Guid.NewGuid() });

    private static MessageEnvelope DeliveryPickedUp(Guid orderId) =>
        Command("DeliveryPickedUp", orderId, new { deliveryId = Guid.NewGuid(), courierId = "livreur" });

    private Task WaitForStatusAsync(Guid orderId, string status) =>
        EventuallyAsync(async () => await StatusAsync(orderId) == status ? "ok" : null, $"commande en {status}");

    /// <summary>Attend que l'événement soit traité (enregistré dans l'inbox), qu'il ait changé le statut ou non.</summary>
    private Task WaitForProcessedAsync(Guid eventId) =>
        EventuallyAsync(async () => await ProcessedCountAsync(eventId) == 1 ? "ok" : null, $"événement {eventId} traité");

    private async Task<string> StatusAsync(Guid orderId) =>
        (await factory.CreateClientFor(Alice, "CUSTOMER").GetFromJsonAsync<OrderResponse>($"/orders/{orderId}"))!.Status;

    private async Task<int> ProcessedCountAsync(Guid eventId)
    {
        await using var db = factory.NewDbContext();
        return await db.ProcessedMessages.CountAsync(m => m.EventId == eventId);
    }

    private static readonly ConcurrentDictionary<string, BasicGetResult> DeadLetters = new();

    /// <summary>Attend qu'un message, reconnu par son message_id, arrive dans la DLQ de sa file (commandes par défaut).</summary>
    private async Task<BasicGetResult> DeadLetterAsync(string messageId, QueueRoute? queue = null) =>
        await EventuallyAsync(async () =>
        {
            var deadLetterQueue = (queue ?? RabbitMqTopology.Commands).DeadLetterQueue;
            while (await factory.Channel.BasicGetAsync(deadLetterQueue, autoAck: true) is { } message)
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

    // --- Publication ------------------------------------------------------------------------

    [Fact]
    public async Task A_new_order_publishes_order_placed_with_its_envelope_and_correlation_id()
    {
        // Une file de test reçoit ce que la Saga recevrait.
        var queue = (await factory.Channel.QueueDeclareAsync(exclusive: true, autoDelete: true)).QueueName;
        await factory.Channel.QueueBindAsync(queue, RabbitMqTopology.EventsExchange, RabbitMqTopology.OrderPlacedRoutingKey);

        var order = await PlaceOrderAsync("parcours-publication");

        var received = await EventuallyAsync(async () =>
        {
            while (await factory.Channel.BasicGetAsync(queue, autoAck: true) is { } message)
            {
                var envelope = MessageEnvelope.TryParse(message.Body.Span);
                if (envelope?.OrderId == order.Id)
                {
                    return new Received(message, envelope);
                }
            }

            return (Received?)null;
        }, "OrderPlaced publié");

        var (delivery, published) = (received.Delivery, received.Envelope);
        Assert.Equal("OrderPlaced", published.EventType);
        Assert.Equal(1, published.EventVersion);
        Assert.Equal("parcours-publication", published.CorrelationId);
        Assert.Equal(27.30m, published.Payload.GetProperty("totalAmount").GetDecimal());
        Assert.Equal(Alice, published.Payload.GetProperty("customerId").GetString());
        Assert.Equal(published.EventId.ToString(), delivery.BasicProperties.MessageId);
        Assert.Equal("parcours-publication", delivery.BasicProperties.CorrelationId);
        Assert.Equal("OrderPlaced", delivery.BasicProperties.Type);
        Assert.Equal(DeliveryModes.Persistent, delivery.BasicProperties.DeliveryMode);

        await using var db = factory.NewDbContext();
        Assert.NotNull((await db.OutboxMessages.SingleAsync(m => m.OrderId == order.Id)).PublishedAt);
    }

    // --- Consommation -----------------------------------------------------------------------

    [Fact]
    public async Task Cancel_order_cancels_the_order()
    {
        var order = await PlaceOrderAsync("parcours-annulation");

        await SendAsync(Command("CancelOrder", order.Id, new { reason = "PAYMENT_FAILED" }), RabbitMqTopology.CancelOrderRoutingKey);

        await EventuallyAsync(async () => await StatusAsync(order.Id) == "CANCELLED" ? "ok" : null, "commande annulée");
    }

    [Fact]
    public async Task Complete_order_delivers_the_order()
    {
        var order = await PlaceOrderAsync("parcours-livraison");

        await SendAsync(Command("CompleteOrder", order.Id, new { }), RabbitMqTopology.CompleteOrderRoutingKey);

        await EventuallyAsync(async () => await StatusAsync(order.Id) == "DELIVERED" ? "ok" : null, "commande livrée");
    }

    [Fact]
    public async Task A_duplicate_message_is_processed_once()
    {
        var order = await PlaceOrderAsync("parcours-doublon");
        var command = Command("CompleteOrder", order.Id, new { });

        await SendAsync(command, RabbitMqTopology.CompleteOrderRoutingKey);
        await SendAsync(command, RabbitMqTopology.CompleteOrderRoutingKey);

        await EventuallyAsync(async () => factory.Calls.TryGetValue(command.EventId, out var n) && n == 2 ? "ok" : null, "deux livraisons du message");
        Assert.Equal(1, await ProcessedCountAsync(command.EventId));
        Assert.Equal("DELIVERED", await StatusAsync(order.Id));
    }

    [Fact]
    public async Task A_message_redelivered_after_a_crash_is_not_applied_twice()
    {
        var order = await PlaceOrderAsync("parcours-redelivery");
        var command = Command("CancelOrder", order.Id, new { reason = "PAYMENT_FAILED" });
        factory.Faults[command.EventId] = Fault.CrashAfterHandlingOnce;

        await SendAsync(command, RabbitMqTopology.CancelOrderRoutingKey);

        // Premier passage : appliqué puis « crash » avant l'accusé ; second passage, après le délai : reconnu et ignoré.
        await EventuallyAsync(async () => factory.Calls.TryGetValue(command.EventId, out var n) && n == 2 ? "ok" : null, "message revu");
        Assert.Equal(1, await ProcessedCountAsync(command.EventId));
        Assert.Equal("CANCELLED", await StatusAsync(order.Id));
    }

    // --- Événements de Payment et de Delivery (D-25) -----------------------------------------

    [Fact]
    public async Task Payment_and_delivery_events_move_the_order_forward_until_completion()
    {
        var order = await PlaceOrderAsync("parcours-suivi");

        await PublishEventAsync(PaymentAuthorized(order.Id), RabbitMqTopology.PaymentAuthorizedRoutingKey);
        await WaitForStatusAsync(order.Id, "PAID");

        await PublishEventAsync(DeliveryCreated(order.Id), RabbitMqTopology.DeliveryCreatedRoutingKey);
        await WaitForStatusAsync(order.Id, "DELIVERY_PENDING");

        await PublishEventAsync(DeliveryPickedUp(order.Id), RabbitMqTopology.DeliveryPickedUpRoutingKey);
        await WaitForStatusAsync(order.Id, "IN_DELIVERY");

        await SendAsync(Command("CompleteOrder", order.Id, new { }), RabbitMqTopology.CompleteOrderRoutingKey);
        await WaitForStatusAsync(order.Id, "DELIVERED");
    }

    [Fact]
    public async Task A_late_event_does_not_move_the_order_back()
    {
        var order = await PlaceOrderAsync("parcours-retard");
        await PublishEventAsync(DeliveryPickedUp(order.Id), RabbitMqTopology.DeliveryPickedUpRoutingKey);
        await WaitForStatusAsync(order.Id, "IN_DELIVERY");

        // PaymentAuthorized, publié avant mais reçu après : ignoré, et noté comme traité.
        var late = PaymentAuthorized(order.Id);
        await PublishEventAsync(late, RabbitMqTopology.PaymentAuthorizedRoutingKey);

        await WaitForProcessedAsync(late.EventId);
        Assert.Equal("IN_DELIVERY", await StatusAsync(order.Id));
    }

    [Fact]
    public async Task An_event_for_a_cancelled_order_is_ignored()
    {
        var order = await PlaceOrderAsync("parcours-evenement-apres-annulation");
        await SendAsync(Command("CancelOrder", order.Id, new { reason = "PAYMENT_TIMEOUT" }), RabbitMqTopology.CancelOrderRoutingKey);
        await WaitForStatusAsync(order.Id, "CANCELLED");

        var late = PaymentAuthorized(order.Id);
        await PublishEventAsync(late, RabbitMqTopology.PaymentAuthorizedRoutingKey);

        await WaitForProcessedAsync(late.EventId);
        Assert.Equal("CANCELLED", await StatusAsync(order.Id));
    }

    [Fact]
    public async Task An_event_without_its_required_fields_goes_to_the_events_dead_letter_queue()
    {
        var order = await PlaceOrderAsync("parcours-evenement-incomplet");
        var incomplete = Command("DeliveryPickedUp", order.Id, new { deliveryId = Guid.NewGuid() });

        await PublishEventAsync(incomplete, RabbitMqTopology.DeliveryPickedUpRoutingKey);

        var dead = await DeadLetterAsync(incomplete.EventId.ToString(), RabbitMqTopology.Events);
        Assert.Contains("champs obligatoires", Header(dead, RabbitMqTopology.ErrorHeader));
        Assert.Equal("PENDING_PAYMENT", await StatusAsync(order.Id));
    }

    // --- Messages non traitables ------------------------------------------------------------

    [Fact]
    public async Task An_unreadable_message_goes_to_the_dead_letter_queue()
    {
        var messageId = Guid.NewGuid().ToString();

        await SendRawAsync("pas du json"u8.ToArray(), RabbitMqTopology.CancelOrderRoutingKey, new BasicProperties { MessageId = messageId });

        var dead = await DeadLetterAsync(messageId);
        Assert.Equal("pas du json", Encoding.UTF8.GetString(dead.Body.Span));
        Assert.Contains("illisible", Header(dead, RabbitMqTopology.ErrorHeader));
    }

    [Fact]
    public async Task A_command_for_an_unknown_order_goes_to_the_dead_letter_queue()
    {
        var command = Command("CancelOrder", Guid.NewGuid(), new { reason = "PAYMENT_FAILED" });

        await SendAsync(command, RabbitMqTopology.CancelOrderRoutingKey);

        Assert.Contains("inconnue", Header(await DeadLetterAsync(command.EventId.ToString()), RabbitMqTopology.ErrorHeader));
    }

    [Fact]
    public async Task An_unknown_version_goes_to_the_dead_letter_queue()
    {
        var order = await PlaceOrderAsync("parcours-version");
        var command = Command("CompleteOrder", order.Id, new { }, version: 2);

        await SendAsync(command, RabbitMqTopology.CompleteOrderRoutingKey);

        Assert.Contains("Version 2", Header(await DeadLetterAsync(command.EventId.ToString()), RabbitMqTopology.ErrorHeader));
        Assert.Equal("PENDING_PAYMENT", await StatusAsync(order.Id));
    }

    [Fact]
    public async Task Completing_a_cancelled_order_goes_to_the_dead_letter_queue()
    {
        var order = await PlaceOrderAsync("parcours-transition");
        await SendAsync(Command("CancelOrder", order.Id, new { reason = "PAYMENT_FAILED" }), RabbitMqTopology.CancelOrderRoutingKey);
        await EventuallyAsync(async () => await StatusAsync(order.Id) == "CANCELLED" ? "ok" : null, "commande annulée");

        var complete = Command("CompleteOrder", order.Id, new { });
        await SendAsync(complete, RabbitMqTopology.CompleteOrderRoutingKey);

        Assert.Contains("CANCELLED", Header(await DeadLetterAsync(complete.EventId.ToString()), RabbitMqTopology.ErrorHeader));
        Assert.Equal("CANCELLED", await StatusAsync(order.Id));
        Assert.Equal(0, await ProcessedCountAsync(complete.EventId));
    }

    [Fact]
    public async Task A_message_that_keeps_failing_goes_to_the_dead_letter_queue_after_bounded_retries()
    {
        var order = await PlaceOrderAsync("parcours-retries");
        var command = Command("CancelOrder", order.Id, new { reason = "PAYMENT_FAILED" });
        factory.Faults[command.EventId] = Fault.AlwaysFail;

        await SendAsync(command, RabbitMqTopology.CancelOrderRoutingKey);

        var dead = await DeadLetterAsync(command.EventId.ToString());
        var maxRetries = new RabbitMqOptions().MaxRetries;
        Assert.Equal(maxRetries.ToString(), Header(dead, RabbitMqTopology.RetryCountHeader));
        Assert.Equal(maxRetries + 1, factory.Calls[command.EventId]);
        Assert.Equal("PENDING_PAYMENT", await StatusAsync(order.Id));
    }
}

public record Received(BasicGetResult Delivery, MessageEnvelope Envelope);
