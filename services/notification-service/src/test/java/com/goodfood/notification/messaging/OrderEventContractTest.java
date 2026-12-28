package com.goodfood.notification.messaging;

import static org.assertj.core.api.Assertions.assertThat;
import static org.assertj.core.api.Assertions.tuple;

import com.goodfood.notification.NotificationProperties;
import com.goodfood.notification.NotificationProperties.EmailProvider;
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
import org.junit.jupiter.params.ParameterizedTest;
import org.junit.jupiter.params.provider.ValueSource;
import org.springframework.amqp.core.Binding;
import org.springframework.amqp.core.Declarables;
import org.springframework.amqp.core.Exchange;
import tools.jackson.databind.JsonNode;
import tools.jackson.databind.json.JsonMapper;
import tools.jackson.dataformat.yaml.YAMLMapper;

/** Le code lit et écoute bien ce que décrivent les contrats du dossier apis/, à la racine du dépôt. */
public class OrderEventContractTest {

    public static final String ORDER_PLACED_EXAMPLE = officialExample("order-placed");
    public static final String ORDER_CANCELLED_EXAMPLE = officialExample("order-cancelled");
    public static final String DELIVERY_COMPLETED_EXAMPLE = officialExample("delivery-completed");

    public static final String ORDER_CANCELLED_SCHEMA = contractFile("events/order-cancelled.v1.schema.json");

    @ParameterizedTest
    @ValueSource(strings = {"order-placed", "order-cancelled", "delivery-completed"})
    void official_example_is_valid_and_readable(String eventName) {
        String example = officialExample(eventName);

        assertThat(eventSchema(eventName).validate(example, InputFormat.JSON)).isEmpty();

        MessageEnvelope envelope = MessageEnvelope.read(example.getBytes(StandardCharsets.UTF_8));

        JsonNode message = JsonMapper.shared().readTree(example);
        assertThat(envelope.eventId()).hasToString(message.get("eventId").asString());
        assertThat(envelope.eventType()).isEqualTo(message.get("eventType").asString());
        assertThat(envelope.correlationId()).isEqualTo(message.get("correlationId").asString());
        assertThat(envelope.orderId()).hasToString(message.get("orderId").asString());
        assertThat(envelope.occurredAt()).isEqualTo(message.get("occurredAt").asString());
        assertThat(envelope.payload()).isEqualTo(message.get("payload"));
    }

    @Test
    void names_match_the_contract() {
        JsonNode orderChannels = contract("order-service.v1.yaml").get("channels");
        JsonNode deliveryChannels = contract("delivery-service.v1.yaml").get("channels");
        // Lu chez Order seulement : le contrat de Delivery l'écrit par un alias YAML, que Jackson ne suit pas.
        JsonNode exchange = orderChannels.at("/orderPlaced/bindings/amqp/exchange");
        String eventsExchange = exchange.get("name").asString();
        String orderPlacedKey = orderChannels.at("/orderPlaced/address").asString();
        String orderCancelledKey = orderChannels.at("/orderCancelled/address").asString();
        String deliveryCompletedKey = deliveryChannels.at("/deliveryCompleted/address").asString();
        JsonNode ourQueue = contract("notification-service.v1.yaml").at("/channels/notificationEvents");
        String ourQueueName = ourQueue.get("address").asString();

        Declarables declared = new RabbitMqConfiguration()
                .exchangesAndQueues(new NotificationProperties(Duration.ofSeconds(5), 3, EmailProvider.MOCK));

        assertThat(declared.getDeclarablesByType(Exchange.class))
                .extracting(Exchange::getName, Exchange::getType, Exchange::isDurable, Exchange::isAutoDelete)
                .contains(
                        tuple(
                                eventsExchange,
                                exchange.get("type").asString(),
                                exchange.get("durable").asBoolean(),
                                exchange.get("autoDelete").asBoolean()),
                        // Ses réglages ne sont écrits que dans le tableau des échanges d'apis/asyncapi/README.md.
                        tuple(RabbitMqConfiguration.DEAD_LETTER_EXCHANGE, "direct", true, false));
        assertThat(declared.getDeclarablesByType(Binding.class))
                .extracting(Binding::getExchange, Binding::getRoutingKey, Binding::getDestination)
                .contains(
                        tuple(eventsExchange, orderPlacedKey, ourQueueName),
                        tuple(eventsExchange, orderCancelledKey, ourQueueName),
                        tuple(eventsExchange, deliveryCompletedKey, ourQueueName));
        // Comme dans les autres contrats, ces noms ne sont écrits que dans la description de la file.
        assertThat(ourQueue.get("description").asString()).contains(
                orderPlacedKey,
                orderCancelledKey,
                deliveryCompletedKey,
                RabbitMqConfiguration.RETRY_QUEUE,
                RabbitMqConfiguration.DEAD_LETTER_QUEUE,
                RabbitMqConfiguration.DEAD_LETTER_EXCHANGE);
    }

    private static Schema eventSchema(String eventName) {
        SchemaRegistryConfig checkingDatesAndIds = SchemaRegistryConfig.builder().formatAssertionsEnabled(true).build();
        return SchemaRegistry.withDefaultDialect(SpecificationVersion.DRAFT_2020_12, registry -> registry
                        .schemas(OrderEventContractTest::schemaAt)
                        .schemaRegistryConfig(checkingDatesAndIds))
                .getSchema(SchemaLocation.of("https://goodfood.example/events/" + eventName + ".v1.schema.json"));
    }

    /** L'adresse d'un schéma n'existe pas sur Internet : elle finit par le nom d'un fichier d'apis/events. */
    private static String schemaAt(String url) {
        return contractFile("events/" + url.substring(url.lastIndexOf('/') + 1));
    }

    static JsonNode contract(String fileName) {
        return YAMLMapper.shared().readTree(contractFile("asyncapi/" + fileName));
    }

    private static String officialExample(String eventName) {
        return contractFile("events/examples/" + eventName + ".v1.json");
    }

    private static String contractFile(String path) {
        try {
            return Files.readString(Path.of("../../apis", path));
        } catch (IOException e) {
            throw new UncheckedIOException(e);
        }
    }
}
