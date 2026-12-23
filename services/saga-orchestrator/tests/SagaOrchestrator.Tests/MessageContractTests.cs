using System.Text.Json;
using Json.Schema;
using SagaOrchestrator.Domain;
using SagaOrchestrator.Messaging;

namespace SagaOrchestrator.Tests;

/// <summary>
/// Les schémas de apis/events/ sont le contrat partagé avec Order, Payment et Delivery : les
/// commandes envoyées par la Saga doivent les respecter, et la Saga doit savoir lire les
/// exemples des messages qu'elle reçoit.
/// </summary>
public class MessageContractTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 12, 30, 0, TimeSpan.Zero);

    public static readonly string EventsDirectory = Path.Combine(FindRepositoryRoot(), "apis", "events");

    private static readonly Lazy<Dictionary<string, JsonSchema>> Schemas = new(() =>
    {
        // Les schémas se citent par leur nom de fichier, résolu par rapport à leur $id : il
        // suffit de les charger tous dans le même registre, l'enveloppe et l'adresse d'abord.
        var registry = new SchemaRegistry();
        var options = new BuildOptions { SchemaRegistry = registry };
        var files = Directory.GetFiles(EventsDirectory, "*.schema.json")
            .OrderBy(f => f.Contains("envelope") || f.Contains("address") ? 0 : 1);
        return files.ToDictionary(
            f => Path.GetFileName(f),
            f => JsonSchema.Build(JsonDocument.Parse(File.ReadAllText(f)).RootElement, options));
    });

    /// <summary>Racine du dépôt : le dossier qui contient apis/events.</summary>
    public static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "apis", "events")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("Dossier apis/events introuvable au-dessus des tests.");
    }

    private static void AssertValid(string schemaFile, JsonElement message)
    {
        var results = Schemas.Value[schemaFile].Evaluate(message, new EvaluationOptions { OutputFormat = OutputFormat.List });
        Assert.True(
            results.IsValid,
            string.Join("; ", (results.Details ?? []).Where(d => d.Errors is not null)
                .SelectMany(d => d.Errors!.Select(e => $"{d.InstanceLocation}: {e.Value}"))));
    }

    private static MessageEnvelope Example(string name) =>
        MessageEnvelope.TryParse(File.ReadAllBytes(Path.Combine(EventsDirectory, "examples", name)))
        ?? throw new InvalidDataException($"Exemple {name} illisible.");

    private static readonly OrderSaga Saga = OrderSaga.Start(
        new PlacedOrder(
            Guid.Parse("0194f3a2-5b00-7c11-8d22-4e5f6a7b8c90"),
            "c0a8012e-demo-parcours-1",
            "6f1c2a9e-0b7d-4c55-9a51-3d2f8e7b1c40",
            Guid.Parse("0b6f1c2a-0001-4000-8000-000000000001"),
            27.30m,
            "EUR",
            new DeliveryRequest
            {
                RestaurantName = "GoodFood Lille Centre",
                // Retrait : ni code postal ni pays, comme dans OrderPlaced. Les champs absents ne doivent pas devenir null.
                PickupAddress = new PostalAddress("12 rue Faidherbe", null, "Lille", null),
                DeliveryAddress = new PostalAddress("8 place du Théâtre", "59800", "Lille", "FR", "3e étage"),
            }),
        Now,
        new SagaTimeouts()).Saga;

    public static TheoryData<string, string> Commands => new()
    {
        { nameof(InitiatePayment), "initiate-payment.v1.schema.json" },
        { nameof(CreateDelivery), "create-delivery.v1.schema.json" },
        { nameof(CancelOrder), "cancel-order.v1.schema.json" },
        { nameof(CompleteOrder), "complete-order.v1.schema.json" },
    };

    private static SagaCommand Command(string name) => name switch
    {
        nameof(InitiatePayment) => new InitiatePayment(Guid.NewGuid(), Saga.Amount, Saga.Currency),
        nameof(CreateDelivery) => new CreateDelivery(Guid.NewGuid(), Saga.CustomerId, Saga.RestaurantId, Saga.Delivery),
        nameof(CancelOrder) => new CancelOrder(Guid.NewGuid(), SagaFailures.PaymentFailed),
        nameof(CompleteOrder) => new CompleteOrder(Guid.NewGuid()),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    [Theory]
    [MemberData(nameof(Commands))]
    public void Each_command_sent_by_the_saga_respects_its_schema(string command, string schema)
    {
        var message = OutboxMessage.For(Saga, Command(command), Now);

        AssertValid(schema, JsonDocument.Parse(message.Body).RootElement);
    }

    [Fact]
    public void A_command_carries_the_saga_correlation_and_its_command_id()
    {
        var command = Command(nameof(InitiatePayment));

        var envelope = OutboxMessage.For(Saga, command, Now).Envelope();

        Assert.Equal((command.CommandId, Saga.OrderId, Saga.CorrelationId), (envelope.EventId, envelope.OrderId, envelope.CorrelationId));
    }

    [Fact]
    public void The_order_placed_example_gives_the_saga_its_amount_and_addresses()
    {
        var placed = Example("order-placed.v1.json").ReadPayload<OrderPlacedPayload>();

        Assert.Equal((27.30m, "EUR", "GoodFood Lille Centre"), (placed.TotalAmount, placed.Currency, placed.RestaurantName));
        Assert.Equal(new PostalAddress("12 rue Faidherbe", null, "Lille", null), placed.PickupAddress);
        Assert.Equal("59800", placed.DeliveryAddress!.PostalCode);
    }

    [Fact]
    public void The_payment_and_delivery_examples_are_read_without_losing_a_field()
    {
        Assert.NotEqual(Guid.Empty, Example("payment-authorized.v1.json").ReadPayload<PaymentAuthorizedPayload>().PaymentId);
        var failed = Example("payment-failed.v1.json").ReadPayload<PaymentFailedPayload>();
        Assert.False(string.IsNullOrEmpty(failed.Failure) || string.IsNullOrEmpty(failed.Reason));
        Assert.NotEqual(Guid.Empty, Example("delivery-created.v1.json").ReadPayload<DeliveryCreatedPayload>().DeliveryId);
        Assert.False(string.IsNullOrEmpty(Example("delivery-failed.v1.json").ReadPayload<DeliveryFailedPayload>().Reason));
        Assert.NotEqual(Guid.Empty, Example("delivery-completed.v1.json").ReadPayload<DeliveryCompletedPayload>().DeliveryId);
    }

    [Fact]
    public void Every_listened_routing_key_and_every_command_route_is_in_the_saga_contract()
    {
        var contract = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "apis", "asyncapi", "saga-orchestrator.v1.yaml"));
        var routes = Commands.Select(row => RabbitMqTopology.Route(Command((string)row[0])).RoutingKey);

        Assert.All(RabbitMqTopology.ListenedRoutingKeys.Concat(routes), key => Assert.Contains(key, contract));
        Assert.Contains($"address: {RabbitMqTopology.EventsQueue}", contract);
    }
}
