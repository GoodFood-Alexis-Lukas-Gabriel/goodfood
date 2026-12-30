using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using SagaOrchestrator.Data;
using SagaOrchestrator.Domain;
using SagaOrchestrator.Messaging;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace SagaOrchestrator.Tests;

/// <summary>
/// Un vrai PostgreSQL et un vrai RabbitMQ (Docker requis), sans la Saga : les tests y lancent un
/// ou plusieurs pods (<see cref="SagaPod"/>), les arrêtent et les relancent. Le test joue Order,
/// Payment et Delivery : il publie leurs événements et reçoit les commandes de la Saga dans sa
/// propre file, liée aux routing keys des commandes.
/// </summary>
public class SagaTestBroker : IAsyncLifetime
{
    public static readonly string[] CommandRoutingKeys = ["payment.initiate", "delivery.create", "order.cancel", "order.complete"];

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder(PostgresSagaDatabase.PostgresImage).Build();

    // Même image que les tests d'Order (à aligner avec l'infra, GF-65).
    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder("rabbitmq:4-management-alpine").Build();

    public string PostgresConnectionString => _postgres.GetConnectionString();

    public string RabbitMqUri => _rabbit.GetConnectionString();

    /// <summary>Commandes reçues par le test, dans l'ordre d'arrivée.</summary>
    public ConcurrentQueue<(string RoutingKey, MessageEnvelope Envelope)> Received { get; } = new();

    public IConnection Connection { get; private set; } = null!;

    public IChannel Channel { get; private set; } = null!;

    public string CommandsQueue { get; private set; } = "";

    public virtual async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _rabbit.StartAsync());
        // Base migrée avant le démarrage des pods, comme le ferait la commande « migrate ».
        await using (var db = NewDbContext())
        {
            await db.Database.MigrateAsync();
        }

        Connection = await new ConnectionFactory { Uri = new Uri(RabbitMqUri) }.CreateConnectionAsync();
        Channel = await Connection.CreateChannelAsync();
        await RabbitMqTopology.DeclareAsync(Channel, SagaPod.RetryDelay, CancellationToken.None);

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
    }

    public SagaDbContext NewDbContext()
    {
        var options = new DbContextOptionsBuilder<SagaDbContext>();
        SagaDatabase.Configure(options, PostgresConnectionString);
        return new SagaDbContext(options.Options);
    }

    public virtual async Task DisposeAsync()
    {
        await Channel.DisposeAsync();
        await Connection.DisposeAsync();
        await _rabbit.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    /// <summary>Coupe RabbitMQ sans arrêter son conteneur, qui changerait de port en repartant.</summary>
    public Task StopRabbitMqAsync() => RabbitMqCtlAsync("stop_app");

    /// <summary>Relance RabbitMQ et attend la connexion du test, que le client rétablit seul.</summary>
    public async Task StartRabbitMqAsync()
    {
        await RabbitMqCtlAsync("start_app");
        await SagaScenario.EventuallyAsync(() => Task.FromResult(Channel.IsOpen ? "ouvert" : null), "canal du test rétabli");
    }

    private async Task RabbitMqCtlAsync(string command)
    {
        var result = await _rabbit.ExecAsync(["rabbitmqctl", command]);
        Assert.True(result.ExitCode == 0, $"rabbitmqctl {command} : {result.Stderr}");
    }

    public async Task PublishAsync(MessageEnvelope envelope, string routingKey) =>
        await Channel.BasicPublishAsync(RabbitMqTopology.EventsExchange, routingKey, mandatory: false,
            RabbitMqTopology.Properties(envelope), envelope.ToUtf8Bytes());

    public List<MessageEnvelope> CommandsFor(Guid orderId, string eventType) =>
        Received.Where(r => r.Envelope.OrderId == orderId && r.Envelope.EventType == eventType).Select(r => r.Envelope).ToList();

    /// <summary>Attend la n-ième commande de ce type pour cette commande.</summary>
    public Task<MessageEnvelope> CommandAsync(Guid orderId, string eventType, int count = 1) =>
        SagaScenario.EventuallyAsync(
            () => Task.FromResult(CommandsFor(orderId, eventType) is { } found && found.Count >= count ? found[count - 1] : null),
            $"{eventType} n°{count} pour {orderId}");

    public async Task<OrderSaga?> SagaAsync(Guid orderId)
    {
        await using var db = NewDbContext();
        return await db.Sagas.AsNoTracking().SingleOrDefaultAsync(s => s.OrderId == orderId);
    }

    public Task<OrderSaga> SagaInAsync(Guid orderId, SagaState state) =>
        SagaScenario.EventuallyAsync(
            async () => await SagaAsync(orderId) is { } saga && saga.State == state ? saga : null,
            $"Saga {orderId} en {state}");
}

/// <summary>
/// Un pod de la Saga, branché sur <see cref="SagaTestBroker"/>. Délais courts pour que les tests
/// de délai durent quelques secondes ; <paramref name="settings"/> les remplace, et
/// <paramref name="services"/> change des services (par exemple le traitement des événements).
/// </summary>
public class SagaPod(
    SagaTestBroker broker,
    IReadOnlyDictionary<string, string>? settings = null,
    Action<IServiceCollection>? services = null) : WebApplicationFactory<Program>
{
    public static readonly TimeSpan StepTimeout = TimeSpan.FromSeconds(3);
    public const int MaxAttempts = 2;
    public static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(200);

    /// <summary>Démarre le pod : consommateur, publieur de l'outbox, relevé des délais.</summary>
    public SagaPod Start()
    {
        _ = Services;
        return this;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Sagas", broker.PostgresConnectionString);
        builder.UseSetting("RabbitMq:Enabled", "true");
        builder.UseSetting("RabbitMq:Uri", broker.RabbitMqUri);
        builder.UseSetting("RabbitMq:RetryDelayMilliseconds", RetryDelay.TotalMilliseconds.ToString());
        builder.UseSetting("RabbitMq:OutboxPollMilliseconds", "100");
        builder.UseSetting("RabbitMq:ReconnectDelayMilliseconds", "500");
        builder.UseSetting("Saga:StepTimeout", StepTimeout.ToString());
        builder.UseSetting("Saga:MaxAttempts", MaxAttempts.ToString());
        builder.UseSetting("Saga:DeadlineCheckInterval", "00:00:00.200");
        foreach (var (key, value) in settings ?? new Dictionary<string, string>())
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureTestServices(collection => collection.AddSingleton<IStartupFilter, LocalPortFromHostHeader>());
        if (services is not null)
        {
            builder.ConfigureTestServices(services);
        }
    }
}

/// <summary>
/// Le serveur de test n'ouvre pas de vrai port : la connexion n'a pas de port local.
/// On le reprend de l'en-tête Host pour simuler les deux ports de Kestrel (sondes et gestion).
/// </summary>
public sealed class LocalPortFromHostHeader : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((HttpContext context, RequestDelegate nextMiddleware) =>
        {
            context.Connection.LocalPort = context.Request.Host.Port ?? 80;
            return nextMiddleware(context);
        });
        next(app);
    };
}

/// <summary>Messages des autres services, et attente d'un résultat.</summary>
public static class SagaScenario
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    public static async Task<T> EventuallyAsync<T>(Func<Task<T?>> probe, string what)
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

    public static MessageEnvelope Event(string type, Guid orderId, object payload, Guid? eventId = null, int version = 1, string correlationId = "parcours-saga") => new(
        eventId ?? Guid.NewGuid(), type, version, correlationId, orderId, DateTimeOffset.UtcNow,
        JsonSerializer.SerializeToElement(payload, MessageEnvelope.Json));

    public static MessageEnvelope OrderPlaced(Guid orderId, string correlationId = "parcours-saga", Guid? eventId = null) =>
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

    public static MessageEnvelope PaymentAuthorized(Guid orderId) =>
        Event(SagaMessages.PaymentAuthorized, orderId, new { paymentId = Guid.NewGuid() });
}
