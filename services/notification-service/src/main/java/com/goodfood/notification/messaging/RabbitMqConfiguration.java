package com.goodfood.notification.messaging;

import com.goodfood.notification.NotificationProperties;
import java.time.Duration;
import org.springframework.amqp.core.BindingBuilder;
import org.springframework.amqp.core.Declarables;
import org.springframework.amqp.core.DirectExchange;
import org.springframework.amqp.core.ExchangeBuilder;
import org.springframework.amqp.core.Queue;
import org.springframework.amqp.core.QueueBuilder;
import org.springframework.amqp.core.TopicExchange;
import org.springframework.amqp.rabbit.config.ContainerCustomizer;
import org.springframework.amqp.rabbit.listener.SimpleMessageListenerContainer;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;

/** Les noms RabbitMQ de Notification, et ce qu'elle crée au démarrage (règles : apis/asyncapi/README.md). */
@Configuration
public class RabbitMqConfiguration {

    public static final String EVENTS_EXCHANGE = "goodfood.events";
    public static final String DEAD_LETTER_EXCHANGE = "goodfood.dlx";
    /** L'échange sans nom range un message dans la file dont on lui donne le nom. */
    public static final String DEFAULT_EXCHANGE = "";

    public static final String EVENTS_QUEUE = "notification-service.events";
    public static final String RETRY_QUEUE = EVENTS_QUEUE + ".retry";
    public static final String DEAD_LETTER_QUEUE = EVENTS_QUEUE + ".dlq";

    public static final String ORDER_PLACED_ROUTING_KEY = "order.placed";
    public static final String ORDER_CANCELLED_ROUTING_KEY = "order.cancelled";
    public static final String DELIVERY_COMPLETED_ROUTING_KEY = "delivery.completed";

    public static final String RETRY_COUNT_HEADER = "x-retry-count";
    public static final String ERROR_HEADER = "x-error";

    /**
     * RabbitMQ garde ce qui existe déjà et crée le reste. Les deux échanges sont partagés : il refuse le service qui les
     * déclare avec d'autres réglages que les premiers.
     */
    @Bean
    Declarables exchangesAndQueues(NotificationProperties properties) {
        TopicExchange events = ExchangeBuilder.topicExchange(EVENTS_EXCHANGE).durable(true).build();
        DirectExchange deadLetters = ExchangeBuilder.directExchange(DEAD_LETTER_EXCHANGE).durable(true).build();

        Queue eventsQueue = QueueBuilder.durable(EVENTS_QUEUE)
                .deadLetterExchange(DEAD_LETTER_EXCHANGE)
                .deadLetterRoutingKey(DEAD_LETTER_QUEUE)
                .build();
        // Personne ne lit cette file : passé le délai, RabbitMQ remet lui-même le message dans la file principale.
        Queue retryQueue = QueueBuilder.durable(RETRY_QUEUE)
                .ttl((int) properties.retryDelay().toMillis())
                .deadLetterExchange(DEFAULT_EXCHANGE)
                .deadLetterRoutingKey(EVENTS_QUEUE)
                .build();
        Queue deadLetterQueue = QueueBuilder.durable(DEAD_LETTER_QUEUE).build();

        return new Declarables(
                events,
                deadLetters,
                eventsQueue,
                retryQueue,
                deadLetterQueue,
                BindingBuilder.bind(eventsQueue).to(events).with(ORDER_PLACED_ROUTING_KEY),
                BindingBuilder.bind(eventsQueue).to(events).with(ORDER_CANCELLED_ROUTING_KEY),
                BindingBuilder.bind(eventsQueue).to(events).with(DELIVERY_COMPLETED_ROUTING_KEY),
                BindingBuilder.bind(deadLetterQueue).to(deadLetters).with(DEAD_LETTER_QUEUE));
    }

    /**
     * Laisse finir le message en cours : coupé au milieu, il reviendrait et serait traité deux fois. 20 s, c'est plus qu'un
     * envoi (10 s) et l'attente d'une copie (5 s), et moins que les 30 s que Kubernetes laisse à un pod pour s'arrêter.
     */
    @Bean
    ContainerCustomizer<SimpleMessageListenerContainer> shutdownTimeout() {
        return container -> container.setShutdownTimeout(Duration.ofSeconds(20).toMillis());
    }
}
