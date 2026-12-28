package com.goodfood.notification.messaging;

import static com.goodfood.notification.messaging.RabbitMqConfiguration.DEAD_LETTER_EXCHANGE;
import static com.goodfood.notification.messaging.RabbitMqConfiguration.DEAD_LETTER_QUEUE;
import static com.goodfood.notification.messaging.RabbitMqConfiguration.DEFAULT_EXCHANGE;
import static com.goodfood.notification.messaging.RabbitMqConfiguration.ERROR_HEADER;
import static com.goodfood.notification.messaging.RabbitMqConfiguration.EVENTS_QUEUE;
import static com.goodfood.notification.messaging.RabbitMqConfiguration.RETRY_COUNT_HEADER;
import static com.goodfood.notification.messaging.RabbitMqConfiguration.RETRY_QUEUE;

import com.goodfood.notification.NotificationProperties;
import com.goodfood.notification.events.MessageEnvelope;
import com.goodfood.notification.events.MessageRejectedException;
import com.goodfood.notification.messaging.OrderEventHandler.Outcome;
import io.micrometer.core.instrument.Counter;
import io.micrometer.core.instrument.MeterRegistry;
import java.util.Locale;
import java.util.concurrent.ExecutionException;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.TimeoutException;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.slf4j.MDC;
import org.springframework.amqp.core.Message;
import org.springframework.amqp.core.MessageDeliveryMode;
import org.springframework.amqp.rabbit.annotation.RabbitListener;
import org.springframework.amqp.rabbit.connection.CorrelationData;
import org.springframework.amqp.rabbit.connection.CorrelationData.Confirm;
import org.springframework.amqp.rabbit.core.RabbitTemplate;
import org.springframework.stereotype.Component;

/**
 * Lit la file, un message à la fois. Finir sans erreur vaut accusé de réception : RabbitMQ oublie alors le message.
 * Un message en échec est donc recopié avant de finir : dans la file .retry, qui le rend après un délai, ou dans la DLQ,
 * où il attend qu'on le regarde.
 */
@Component
public class OrderEventListener {

    private static final Logger log = LoggerFactory.getLogger(OrderEventListener.class);

    private static final String UNKNOWN_EVENT_TYPE = "unknown";

    private static final int CONFIRMATION_TIMEOUT_MS = 5_000;

    private final OrderEventHandler handler;
    private final RabbitTemplate rabbit;
    private final NotificationProperties properties;
    private final MeterRegistry metrics;

    OrderEventListener(
            OrderEventHandler handler, RabbitTemplate rabbit, NotificationProperties properties, MeterRegistry metrics) {
        this.handler = handler;
        this.rabbit = rabbit;
        this.properties = properties;
        this.metrics = metrics;
        createCounters();
    }

    @RabbitListener(queues = EVENTS_QUEUE)
    public void onMessage(Message message) {
        try {
            MessageEnvelope envelope = MessageEnvelope.read(message.getBody());
            addIdentifiersToLogs(envelope);
            count(metricTypeOf(envelope), process(envelope, message));
        } catch (MessageRejectedException unreadable) {
            count(UNKNOWN_EVENT_TYPE, deadLetter(message, unreadable.getMessage()));
        } finally {
            MDC.clear();
        }
    }

    private Outcome process(MessageEnvelope envelope, Message message) {
        try {
            return handler.handle(envelope);
        } catch (MessageRejectedException rejection) {
            return deadLetter(message, rejection.getMessage());
        } catch (RuntimeException failure) {
            log.warn("Échec du traitement", failure);
            // Seulement le nom de l'erreur sur le message : son texte et sa trace sont dans le journal.
            return retryOrDeadLetter(message, failure.getClass().getSimpleName());
        }
    }

    private Outcome retryOrDeadLetter(Message message, String errorName) {
        int maxRetries = properties.maxRetries();
        int retry = retriesAlreadyDone(message) + 1;
        if (retry > maxRetries) {
            return deadLetter(message, "Échec après %d nouveaux essais : %s".formatted(maxRetries, errorName));
        }
        message.getMessageProperties().setHeader(RETRY_COUNT_HEADER, retry);
        copyTo(DEFAULT_EXCHANGE, RETRY_QUEUE, message);
        log.info("Nouvel essai {} sur {} dans {} ms", retry, maxRetries, properties.retryDelay().toMillis());
        return Outcome.RETRIED;
    }

    private static int retriesAlreadyDone(Message message) {
        Object header = message.getMessageProperties().getHeader(RETRY_COUNT_HEADER);
        return header instanceof Number count ? count.intValue() : 0;
    }

    private Outcome deadLetter(Message message, String reason) {
        message.getMessageProperties().setHeader(ERROR_HEADER, reason);
        copyTo(DEAD_LETTER_EXCHANGE, DEAD_LETTER_QUEUE, message);
        log.error("Message mis en DLQ ({}) : {}", DEAD_LETTER_QUEUE, reason);
        return Outcome.DEAD_LETTERED;
    }

    /** Attend que RabbitMQ confirme la copie. Sinon, l'erreur empêche l'accusé, et RabbitMQ redonne le message. */
    private void copyTo(String exchange, String routingKey, Message message) {
        // Un message reçu a perdu cette marque : sans elle, la copie disparaîtrait si RabbitMQ redémarre.
        message.getMessageProperties().setDeliveryMode(MessageDeliveryMode.PERSISTENT);
        CorrelationData copy = new CorrelationData();
        rabbit.send(exchange, routingKey, message, copy);
        Confirm answer = waitForAnswer(copy);
        if (!answer.ack()) {
            throw new IllegalStateException("RabbitMQ a refusé la copie du message : " + answer.reason());
        }
    }

    private static Confirm waitForAnswer(CorrelationData copy) {
        try {
            return copy.getFuture().get(CONFIRMATION_TIMEOUT_MS, TimeUnit.MILLISECONDS);
        } catch (InterruptedException stopping) {
            Thread.currentThread().interrupt();
            throw new IllegalStateException("Service arrêté avant la confirmation de la copie du message", stopping);
        } catch (ExecutionException | TimeoutException noAnswer) {
            throw new IllegalStateException("RabbitMQ n'a pas confirmé la copie du message", noAnswer);
        }
    }

    /** Chaque ligne du journal écrite pendant le traitement porte ces identifiants, nommés comme dans le contrat. */
    private static void addIdentifiersToLogs(MessageEnvelope envelope) {
        MDC.put("eventId", envelope.eventId().toString());
        MDC.put("eventType", envelope.eventType());
        MDC.put("orderId", envelope.orderId().toString());
        MDC.put("correlationId", envelope.correlationId());
    }

    /** Compteurs créés à zéro dès le démarrage : sinon une alerte ne verrait pas passer le premier message mis en DLQ. */
    private void createCounters() {
        for (Outcome outcome : Outcome.values()) {
            counter(UNKNOWN_EVENT_TYPE, outcome);
            handler.knownEventTypes().forEach(eventType -> counter(eventType, outcome));
        }
    }

    private void count(String eventType, Outcome outcome) {
        counter(eventType, outcome).increment();
    }

    private Counter counter(String eventType, Outcome outcome) {
        return Counter.builder("goodfood.messages.handled")
                .description("Messages reçus, par type et par issue")
                .tag("event_type", eventType)
                .tag("outcome", outcome.name().toLowerCase(Locale.ROOT))
                .register(metrics);
    }

    /** Un type inconnu vient du message : tel quel, chaque nouveau texte reçu créerait un compteur de plus. */
    private String metricTypeOf(MessageEnvelope envelope) {
        String eventType = envelope.eventType();
        return handler.knownEventTypes().contains(eventType) ? eventType : UNKNOWN_EVENT_TYPE;
    }
}
