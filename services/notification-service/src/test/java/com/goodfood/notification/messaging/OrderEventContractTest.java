package com.goodfood.notification.messaging;

import static org.assertj.core.api.Assertions.assertThat;
import static org.assertj.core.api.Assertions.tuple;

import com.goodfood.notification.NotificationProperties;
import com.goodfood.notification.events.MessageEnvelope;
import com.networknt.schema.InputFormat;
import com.networknt.schema.Schema;
import com.networknt.schema.SchemaLocation;
import com.networknt.schema.SchemaRegistry;
import com.networknt.schema.SchemaRegistryConfig;
import com.networknt.schema.SpecificationVersion;
import java.io.IOException;
import java.io.UncheckedIOException;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.time.Duration;
import org.junit.jupiter.api.Test;
import org.springframework.amqp.core.Binding;
import org.springframework.amqp.core.Declarables;
import org.springframework.amqp.core.Exchange;
import tools.jackson.databind.JsonNode;
import tools.jackson.databind.json.JsonMapper;
import tools.jackson.dataformat.yaml.YAMLMapper;

/** Le code lit et écoute bien ce que décrivent les contrats du dossier apis/, à la racine du dépôt. */
class OrderEventContractTest {

    static final String ORDER_PLACED_EXAMPLE = contractFile("events/examples/order-placed.v1.json");

    @Test
    void official_example_is_valid_and_readable() {
        assertThat(orderPlacedSchema().validate(ORDER_PLACED_EXAMPLE, InputFormat.JSON)).isEmpty();

        MessageEnvelope envelope = MessageEnvelope.read(ORDER_PLACED_EXAMPLE.getBytes(StandardCharsets.UTF_8));

        JsonNode message = JsonMapper.shared().readTree(ORDER_PLACED_EXAMPLE);
        assertThat(envelope.eventId()).hasToString(message.get("eventId").asString());
        assertThat(envelope.eventType()).isEqualTo(message.get("eventType").asString());
        assertThat(envelope.correlationId()).isEqualTo(message.get("correlationId").asString());
        assertThat(envelope.orderId()).hasToString(message.get("orderId").asString());
        assertThat(envelope.occurredAt()).isEqualTo(message.get("occurredAt").asString());
        assertThat(envelope.payload()).isEqualTo(message.get("payload"));
    }

    @Test
    void names_match_the_contract() {
        JsonNode published = contract("order-service.v1.yaml").at("/channels/orderPlaced");
        JsonNode exchange = published.at("/bindings/amqp/exchange");
        JsonNode ourContract = contract("notification-service.v1.yaml");
        JsonNode ourQueue = ourContract.at("/channels/notificationEvents");

        Declarables declared = new RabbitMqConfiguration()
                .exchangesAndQueues(new NotificationProperties(Duration.ofSeconds(5), 3));

        assertThat(declared.getDeclarablesByType(Exchange.class))
                .extracting(Exchange::getName, Exchange::getType, Exchange::isDurable, Exchange::isAutoDelete)
                .contains(
                        tuple(
                                exchange.get("name").asString(),
                                exchange.get("type").asString(),
                                exchange.get("durable").asBoolean(),
                                exchange.get("autoDelete").asBoolean()),
                        // Ses réglages ne sont écrits que dans le tableau des échanges d'apis/asyncapi/README.md.
                        tuple(RabbitMqConfiguration.DEAD_LETTER_EXCHANGE, "direct", true, false));
        assertThat(declared.getDeclarablesByType(Binding.class))
                .extracting(Binding::getExchange, Binding::getRoutingKey, Binding::getDestination)
                .contains(tuple(
                        exchange.get("name").asString(),
                        published.get("address").asString(),
                        ourQueue.get("address").asString()));
        // Comme dans les autres contrats, ces trois noms ne sont écrits que dans la description de la file.
        assertThat(ourQueue.get("description").asString()).contains(
                RabbitMqConfiguration.RETRY_QUEUE,
                RabbitMqConfiguration.DEAD_LETTER_QUEUE,
                RabbitMqConfiguration.DEAD_LETTER_EXCHANGE);
        assertThat(new OrderEventHandler(new ProcessedEvents()).knownEventTypes())
                .containsExactlyInAnyOrderElementsOf(ourContract.at("/components/messages").propertyNames());
    }

    private static Schema orderPlacedSchema() {
        SchemaRegistryConfig checkingDatesAndIds = SchemaRegistryConfig.builder().formatAssertionsEnabled(true).build();
        return SchemaRegistry.withDefaultDialect(SpecificationVersion.DRAFT_2020_12, registry -> registry
                        .schemas(OrderEventContractTest::schemaAt)
                        .schemaRegistryConfig(checkingDatesAndIds))
                .getSchema(SchemaLocation.of("https://goodfood.example/events/order-placed.v1.schema.json"));
    }

    /** L'adresse d'un schéma n'existe pas sur Internet : elle finit par le nom d'un fichier d'apis/events. */
    private static String schemaAt(String url) {
        return contractFile("events/" + url.substring(url.lastIndexOf('/') + 1));
    }

    private static JsonNode contract(String fileName) {
        return YAMLMapper.shared().readTree(contractFile("asyncapi/" + fileName));
    }

    private static String contractFile(String path) {
        try {
            return Files.readString(Path.of("../../apis", path));
        } catch (IOException e) {
            throw new UncheckedIOException(e);
        }
    }
}
