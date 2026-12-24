using System.Text.Json;
using System.Text.Json.Nodes;
using Json.Schema;
using OrderService.Domain;
using OrderService.Messaging;

namespace OrderService.Tests;

/// <summary>
/// Les schémas de apis/events/ sont le contrat partagé avec la Saga (Django, Spring…) :
/// les exemples doivent les respecter, et les messages produits par Order aussi.
/// </summary>
public class EventContractTests
{
    private static readonly string EventsDirectory = Path.Combine(OpenApiContractTests.FindRepositoryRoot(), "apis", "events");

    private static readonly Lazy<Dictionary<string, JsonSchema>> Schemas = new(() =>
    {
        // L'enveloppe d'abord : les schémas de messages y renvoient par son $id.
        var registry = new SchemaRegistry();
        var options = new BuildOptions { SchemaRegistry = registry };
        var files = Directory.GetFiles(EventsDirectory, "*.schema.json").OrderBy(f => f.Contains("envelope") ? 0 : 1);
        return files.ToDictionary(
            f => Path.GetFileName(f),
            f => JsonSchema.Build(JsonDocument.Parse(File.ReadAllText(f)).RootElement, options));
    });

    private static EvaluationResults Validate(string schemaFile, JsonElement message) =>
        Schemas.Value[schemaFile].Evaluate(message, new EvaluationOptions { OutputFormat = OutputFormat.List });

    private static void AssertValid(string schemaFile, JsonElement message)
    {
        var results = Validate(schemaFile, message);
        Assert.True(
            results.IsValid,
            string.Join("; ", (results.Details ?? []).Where(d => d.Errors is not null)
                .SelectMany(d => d.Errors!.Select(e => $"{d.InstanceLocation}: {e.Value}"))));
    }

    private static JsonElement Example(string name) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(EventsDirectory, "examples", name))).RootElement;

    /// <summary>Chaque exemple de apis/events/examples/, avec le schéma de même nom.</summary>
    public static TheoryData<string> AllExamples()
    {
        var examples = new TheoryData<string>();
        foreach (var file in Directory.GetFiles(Path.Combine(EventsDirectory, "examples"), "*.json").Order())
        {
            examples.Add(Path.GetFileName(file));
        }

        return examples;
    }

    [Theory]
    [MemberData(nameof(AllExamples))]
    public void Each_example_respects_its_schema(string example)
    {
        AssertValid(example.Replace(".json", ".schema.json"), Example(example));
    }

    [Fact]
    public void Every_message_schema_has_an_example()
    {
        var schemas = Directory.GetFiles(EventsDirectory, "*.schema.json").Select(Path.GetFileName)
            .Where(name => name is not ("envelope.v1.schema.json" or "address.v1.schema.json"));

        Assert.All(schemas, schema =>
            Assert.True(File.Exists(Path.Combine(EventsDirectory, "examples", schema!.Replace(".schema.json", ".json"))), $"Pas d'exemple pour {schema}"));
    }

    [Theory]
    [InlineData("eventId")]
    [InlineData("correlationId")]
    [InlineData("orderId")]
    [InlineData("occurredAt")]
    public void A_message_without_an_envelope_field_is_invalid(string field)
    {
        var message = JsonNode.Parse(Example("cancel-order.v1.json").GetRawText())!.AsObject();
        message.Remove(field);

        Assert.False(Validate("cancel-order.v1.schema.json", JsonSerializer.SerializeToElement(message)).IsValid);
    }

    [Fact]
    public void A_message_of_another_type_is_invalid_for_a_schema()
    {
        Assert.False(Validate("complete-order.v1.schema.json", Example("cancel-order.v1.json")).IsValid);
    }

    [Fact]
    public void The_order_placed_message_written_by_order_service_respects_the_contract()
    {
        var order = Order.Place(
            "6f1c2a9e-0b7d-4c55-9a51-3d2f8e7b1c40",
            Guid.NewGuid(),
            TestDelivery.Lille,
            [new OrderLine(Guid.NewGuid(), "Burger classique", 11.90m, 2), new OrderLine(Guid.NewGuid(), "Frites", 3.5m, 1)],
            DateTimeOffset.UtcNow);

        var outbox = OutboxMessage.OrderPlaced(order, "parcours-1");

        AssertValid("order-placed.v1.schema.json", JsonDocument.Parse(outbox.Body).RootElement);
        Assert.Equal(RabbitMqTopology.EventsExchange, outbox.Exchange);
        Assert.Equal(RabbitMqTopology.OrderPlacedRoutingKey, outbox.RoutingKey);

        var envelope = outbox.Envelope();
        Assert.Equal(outbox.Id, envelope.EventId);
        Assert.Equal(order.Id, envelope.OrderId);
        Assert.Equal("parcours-1", envelope.CorrelationId);
        Assert.Equal(27.30m, envelope.Payload.GetProperty("totalAmount").GetDecimal());
    }

    [Fact]
    public void The_message_bytes_sent_to_the_broker_respect_the_contract()
    {
        var order = Order.Place("client", Guid.NewGuid(), TestDelivery.Lille, [new OrderLine(Guid.NewGuid(), "Burger", 11.90m, 1)], DateTimeOffset.UtcNow);

        var bytes = OutboxMessage.OrderPlaced(order, "parcours-2").Envelope().ToUtf8Bytes();

        AssertValid("order-placed.v1.schema.json", JsonDocument.Parse(bytes).RootElement);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("pas du json")]
    [InlineData("""{"eventId":"00000000-0000-0000-0000-000000000000","eventType":"CancelOrder","eventVersion":1,"correlationId":"c","orderId":"0194f3a2-5b00-7c11-8d22-4e5f6a7b8c90","occurredAt":"2026-12-18T12:00:00Z","payload":{}}""")]
    [InlineData("""{"eventId":"0194f3a3-0000-7000-8000-000000000001","eventType":"CancelOrder","eventVersion":1,"correlationId":"c","orderId":"0194f3a2-5b00-7c11-8d22-4e5f6a7b8c90","occurredAt":"2026-12-18T12:00:00Z"}""")]
    public void An_incomplete_envelope_is_not_read(string body)
    {
        Assert.Null(MessageEnvelope.TryParse(System.Text.Encoding.UTF8.GetBytes(body)));
    }

    [Fact]
    public void The_cancel_order_example_is_read()
    {
        var envelope = MessageEnvelope.TryParse(File.ReadAllBytes(Path.Combine(EventsDirectory, "examples", "cancel-order.v1.json")));

        Assert.NotNull(envelope);
        Assert.Equal(OrderMessages.CancelOrder, envelope.EventType);
        Assert.Equal("PAYMENT_FAILED", envelope.Payload.GetProperty("reason").GetString());
    }
}
