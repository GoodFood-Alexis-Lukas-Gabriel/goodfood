package com.goodfood.notification.messaging;

import static com.goodfood.notification.messaging.OrderEventContractTest.DELIVERY_COMPLETED_EXAMPLE;
import static com.goodfood.notification.messaging.OrderEventContractTest.ORDER_CANCELLED_EXAMPLE;
import static com.goodfood.notification.messaging.OrderEventContractTest.ORDER_PLACED_EXAMPLE;
import static com.goodfood.notification.messaging.OrderEventContractTest.contract;
import static com.goodfood.notification.messaging.RabbitMqConfiguration.DEAD_LETTER_EXCHANGE;
import static com.goodfood.notification.messaging.RabbitMqConfiguration.DEAD_LETTER_QUEUE;
import static com.goodfood.notification.messaging.RabbitMqConfiguration.DELIVERY_COMPLETED_ROUTING_KEY;
import static com.goodfood.notification.messaging.RabbitMqConfiguration.EVENTS_EXCHANGE;
import static com.goodfood.notification.messaging.RabbitMqConfiguration.EVENTS_QUEUE;
import static com.goodfood.notification.messaging.RabbitMqConfiguration.ORDER_CANCELLED_ROUTING_KEY;
import static com.goodfood.notification.messaging.RabbitMqConfiguration.ORDER_PLACED_ROUTING_KEY;
import static org.assertj.core.api.Assertions.assertThat;
import static org.assertj.core.api.Assertions.assertThatThrownBy;
import static org.assertj.core.api.Assertions.catchThrowable;
import static org.awaitility.Awaitility.await;
import static org.junit.jupiter.params.provider.Arguments.argumentSet;
import static org.mockito.ArgumentMatchers.any;
import static org.mockito.ArgumentMatchers.eq;
import static org.mockito.Mockito.calls;
import static org.mockito.Mockito.doCallRealMethod;
import static org.mockito.Mockito.doThrow;
import static org.mockito.Mockito.inOrder;
import static org.mockito.Mockito.mock;
import static org.mockito.Mockito.times;
import static org.mockito.Mockito.verify;

import com.goodfood.notification.NotificationProperties;
import com.goodfood.notification.email.IEmailSender;
import io.micrometer.core.instrument.MeterRegistry;
import io.micrometer.core.instrument.simple.SimpleMeterRegistry;
import java.nio.charset.StandardCharsets;
import java.util.List;
import java.util.UUID;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.extension.ExtendWith;
import org.junit.jupiter.params.ParameterizedTest;
import org.junit.jupiter.params.provider.Arguments;
import org.junit.jupiter.params.provider.FieldSource;
import org.mockito.InOrder;
import org.springframework.amqp.core.AmqpAdmin;
import org.springframework.amqp.core.Message;
import org.springframework.amqp.core.MessageBuilder;
import org.springframework.amqp.core.MessageDeliveryMode;
import org.springframework.amqp.core.MessageProperties;
import org.springframework.amqp.rabbit.core.RabbitTemplate;
import org.springframework.amqp.rabbit.listener.RabbitListenerEndpointRegistry;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.boot.test.system.CapturedOutput;
import org.springframework.boot.test.system.OutputCaptureExtension;
import org.springframework.boot.test.web.server.LocalServerPort;
import org.springframework.boot.testcontainers.service.connection.ServiceConnection;
import org.springframework.http.HttpStatus;
import org.springframework.test.context.bean.override.mockito.MockitoSpyBean;
import org.springframework.test.web.servlet.client.RestTestClient;
import org.testcontainers.junit.jupiter.Container;
import org.testcontainers.junit.jupiter.Testcontainers;
import org.testcontainers.rabbitmq.RabbitMQContainer;
import tools.jackson.databind.json.JsonMapper;
import tools.jackson.databind.node.ObjectNode;

/** Ce que devient un message reçu, avec un vrai RabbitMQ : traité, ignoré, réessayé ou mis en DLQ. */
@Testcontainers
@SpringBootTest(
        webEnvironment = SpringBootTest.WebEnvironment.RANDOM_PORT,
        properties = {
            // Au lieu de 5 s : les trois nouveaux essais tiennent dans deux secondes.
            "notification.retry-delay=500ms",
            // Jamais de vrai e-mail, même dans un terminal où les clés de Mailjet sont exportées.
            "notification.provider=mock"
        })
@ExtendWith(OutputCaptureExtension.class)
class OrderEventListenerTest {

    @Container
    @ServiceConnection
    private static final RabbitMQContainer RABBIT_MQ = new RabbitMQContainer("rabbitmq:4-management-alpine");

    static final List<Arguments> EVENTS_AND_THEIR_EMAIL = List.of(
            argumentSet("commande passée", ORDER_PLACED_ROUTING_KEY, ORDER_PLACED_EXAMPLE,
                    "Votre commande GoodFood est reçue"),
            argumentSet("commande annulée", ORDER_CANCELLED_ROUTING_KEY, ORDER_CANCELLED_EXAMPLE,
                    "Votre commande GoodFood est annulée"),
            argumentSet("commande livrée", DELIVERY_COMPLETED_ROUTING_KEY, DELIVERY_COMPLETED_EXAMPLE,
                    "Votre commande GoodFood est livrée"));

    private static final String UNREADABLE = "Enveloppe illisible ou incomplète";

    static final List<Arguments> UNTREATABLE_MESSAGES = List.of(
            argumentSet("JSON coupé", "{\"eventId\": ", UNREADABLE),
            argumentSet("champ manquant", orderPlaced().without("orderId").toString(), UNREADABLE),
            argumentSet("identifiant vide", orderPlaced().put("eventId", "").toString(), UNREADABLE),
            argumentSet("version inconnue", orderPlaced().put("eventVersion", 2).toString(),
                    "Version 2 de OrderPlaced inconnue"),
            argumentSet("type inconnu", orderPlaced().put("eventType", "OrderShipped").toString(),
                    "Type de message inconnu : OrderShipped"));

    @Autowired
    private RabbitTemplate rabbit;

    @Autowired
    private AmqpAdmin rabbitAdmin;

    @Autowired
    private RabbitListenerEndpointRegistry listeners;

    @Autowired
    private NotificationProperties properties;

    @Autowired
    private MeterRegistry metrics;

    @Autowired
    private OrderEventHandler handler;

    /** Le simulateur, auquel un test peut demander d'échouer. */
    @MockitoSpyBean
    private IEmailSender emailSender;

    @LocalServerPort
    private int port;

    /** Chaque message arrive seul, sans celui qui le précède dans la vie d'une commande : l'ordre ne compte pas. */
    @ParameterizedTest
    @FieldSource("EVENTS_AND_THEIR_EMAIL")
    void duplicate_is_handled_once_and_counted(String routingKey, String example, String subject) {
        UUID eventId = UUID.randomUUID();
        ObjectNode event = withEventId(example, eventId);
        String eventType = event.get("eventType").asString();
        double appliedBefore = countOf(eventType, "applied");
        double alreadyDoneBefore = countOf(eventType, "already_done");

        publish(routingKey, event.toString());
        publish(routingKey, event.toString());

        await().untilAsserted(() ->
                assertThat(countOf(eventType, "already_done")).isEqualTo(alreadyDoneBefore + 1));
        assertThat(countOf(eventType, "applied")).isEqualTo(appliedBefore + 1);
        verify(emailSender, times(1)).send(eq(eventId), eq(subject), any());
    }

    @Test
    void message_counters_are_published_for_prometheus() {
        get("/actuator/prometheus")
                .expectStatus().isOk()
                .expectBody(String.class).value(published -> assertThat(published)
                        .contains("goodfood_messages_handled_total{event_type=\"OrderPlaced\",outcome=\"applied\"}"));
    }

    @ParameterizedTest
    @FieldSource("UNTREATABLE_MESSAGES")
    void unreadable_or_unknown_message_is_set_aside(String message, String reason) {
        double deadLetteredBefore = countOf("unknown", "dead_lettered");

        publish(message);

        Message deadLetter = nextDeadLetter();
        assertThat(deadLetter.getBody()).asString(StandardCharsets.UTF_8).isEqualTo(message);
        assertThat(deadLetter.getMessageProperties().getHeaders())
                .containsEntry("x-error", reason)
                .doesNotContainKey("x-retry-count");
        await().untilAsserted(() ->
                assertThat(countOf("unknown", "dead_lettered")).isEqualTo(deadLetteredBefore + 1));
    }

    @Test
    void failing_message_is_set_aside_after_three_retries_and_the_next_one_passes() {
        double appliedBefore = countOf("OrderPlaced", "applied");
        UUID failing = UUID.randomUUID();
        UUID next = UUID.randomUUID();
        doThrow(new IllegalStateException("panne simulée")).when(emailSender).send(eq(failing), any(), any());

        publish(orderPlaced(failing).toString());
        publish(orderPlaced(next).toString());

        Message deadLetter = nextDeadLetter();
        assertThat(deadLetter.getMessageProperties().getHeaders())
                .containsEntry("x-retry-count", 3)
                .containsEntry("x-error", "Échec après 3 nouveaux essais : IllegalStateException");
        assertThat(deadLetter.getMessageProperties().getReceivedDeliveryMode()).isEqualTo(MessageDeliveryMode.PERSISTENT);
        verify(emailSender, times(4)).send(eq(failing), any(), any());
        InOrder nextPassesBetweenTwoTries = inOrder(emailSender);
        nextPassesBetweenTwoTries.verify(emailSender, calls(1)).send(eq(failing), any(), any());
        nextPassesBetweenTwoTries.verify(emailSender, calls(1)).send(eq(next), any(), any());
        nextPassesBetweenTwoTries.verify(emailSender, calls(1)).send(eq(failing), any(), any());

        // La panne est finie : le message est rejoué comme le dit le README, son contenu seul, dans notre file.
        doCallRealMethod().when(emailSender).send(eq(failing), any(), any());
        rabbit.send(EVENTS_QUEUE, MessageBuilder.withBody(deadLetter.getBody()).build());

        await().untilAsserted(() -> assertThat(countOf("OrderPlaced", "applied")).isEqualTo(appliedBefore + 2));
    }

    @Test
    void message_stays_in_the_queue_until_its_copy_is_confirmed() {
        double deadLetteredBefore = countOf("unknown", "dead_lettered");
        double givenBackBefore = messagesGivenBackToRabbitMq();
        rabbitAdmin.deleteExchange(DEAD_LETTER_EXCHANGE); // RabbitMQ refuse alors la copie vers la DLQ.
        try {
            publish("illisible");

            await().untilAsserted(() -> assertThat(messagesGivenBackToRabbitMq()).isGreaterThan(givenBackBefore));
        } finally {
            // Les autres tests partagent ce RabbitMQ. Écoute arrêtée : une copie envoyée à l'échange avant qu'il soit relié
            // à la DLQ serait perdue.
            listeners.stop();
            rabbitAdmin.initialize();
            listeners.start();
        }

        assertThat(nextDeadLetter().getBody()).asString(StandardCharsets.UTF_8).isEqualTo("illisible");
        await().untilAsserted(() ->
                assertThat(countOf("unknown", "dead_lettered")).isEqualTo(deadLetteredBefore + 1));
    }

    @Test
    void copy_never_confirmed_is_a_failure() {
        OrderEventListener listener = listenerWithSilentRabbitMq();

        assertThatThrownBy(() -> listener.onMessage(new Message("illisible".getBytes(StandardCharsets.UTF_8))))
                .isInstanceOf(IllegalStateException.class)
                .hasMessage("RabbitMQ n'a pas confirmé la copie du message");
    }

    @Test
    void interrupted_wait_for_the_confirmation_is_a_failure() {
        OrderEventListener listener = listenerWithSilentRabbitMq();
        Thread.currentThread().interrupt();

        Throwable failure = catchThrowable(() ->
                listener.onMessage(new Message("illisible".getBytes(StandardCharsets.UTF_8))));

        boolean stillInterrupted = Thread.interrupted(); // Lu et effacé : les autres tests partagent ce fil.
        assertThat(failure)
                .isInstanceOf(IllegalStateException.class)
                .hasMessage("Service arrêté avant la confirmation de la copie du message");
        assertThat(stillInterrupted).isTrue();
    }

    @Test
    void correlation_id_is_in_the_logs(CapturedOutput output) {
        ObjectNode message = orderPlaced().put("correlationId", "parcours-d-awa");

        publish(message.toString());

        await().untilAsserted(() ->
                assertThat(output).containsPattern("E-mail simulé.*\"correlationId\":\"parcours-d-awa\""));
        // Le journal suit la commande, sans dire qui l'a passée ni où elle part.
        assertThat(output).doesNotContain(
                message.at("/payload/customerId").asString(),
                message.at("/payload/deliveryAddress/street").asString());
    }

    @Test
    void every_message_of_our_contract_has_its_email() {
        assertThat(handler.knownEventTypes()).containsExactlyInAnyOrderElementsOf(
                contract("notification-service.v1.yaml").at("/components/messages").propertyNames());
    }

    @Test
    void stopped_listening_fails_the_liveness_probe() {
        assertLivenessAnswers(HttpStatus.OK);

        listeners.stop();
        try {
            assertLivenessAnswers(HttpStatus.SERVICE_UNAVAILABLE);
        } finally {
            listeners.start(); // Les autres tests partagent ce service.
        }
    }

    /** L'exemple officiel, avec un eventId neuf : le service se souvient des messages des autres tests. */
    private static ObjectNode orderPlaced() {
        return orderPlaced(UUID.randomUUID());
    }

    private static ObjectNode orderPlaced(UUID eventId) {
        return withEventId(ORDER_PLACED_EXAMPLE, eventId);
    }

    private static ObjectNode withEventId(String example, UUID eventId) {
        ObjectNode event = (ObjectNode) JsonMapper.shared().readTree(example);
        return event.put("eventId", eventId.toString());
    }

    /** RabbitMQ prend la copie, mais ne la confirme jamais. */
    private OrderEventListener listenerWithSilentRabbitMq() {
        return new OrderEventListener(handler, mock(RabbitTemplate.class), properties, new SimpleMeterRegistry());
    }

    /** Comme Order Service quand une commande est passée. */
    private void publish(String message) {
        publish(ORDER_PLACED_ROUTING_KEY, message);
    }

    private void publish(String routingKey, String message) {
        rabbit.send(EVENTS_EXCHANGE, routingKey,
                MessageBuilder.withBody(message.getBytes(StandardCharsets.UTF_8))
                        .setContentType(MessageProperties.CONTENT_TYPE_JSON)
                        .build());
    }

    private Message nextDeadLetter() {
        Message deadLetter = rabbit.receive(DEAD_LETTER_QUEUE, 10_000);
        assertThat(deadLetter).as("message mis en DLQ en moins de 10 s").isNotNull();
        return deadLetter;
    }

    private double countOf(String eventType, String outcome) {
        return metrics.get("goodfood.messages.handled")
                .tags("event_type", eventType, "outcome", outcome)
                .counter().count();
    }

    /** Compté par le client RabbitMQ : les messages reçus dont le service a refusé d'accuser réception. */
    private double messagesGivenBackToRabbitMq() {
        return metrics.get("rabbitmq.rejected").counter().count();
    }

    private void assertLivenessAnswers(HttpStatus expected) {
        get("/actuator/health/liveness").expectStatus().isEqualTo(expected);
    }

    private RestTestClient.ResponseSpec get(String path) {
        return RestTestClient.bindToServer().baseUrl("http://localhost:" + port).build().get().uri(path).exchange();
    }
}
