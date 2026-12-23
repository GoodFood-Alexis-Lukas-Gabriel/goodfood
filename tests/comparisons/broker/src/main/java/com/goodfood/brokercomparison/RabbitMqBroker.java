package com.goodfood.brokercomparison;

import java.nio.charset.StandardCharsets;
import java.util.Map;
import java.util.concurrent.ConcurrentHashMap;

import jakarta.annotation.PostConstruct;
import jakarta.annotation.PreDestroy;
import org.springframework.amqp.core.AmqpAdmin;
import org.springframework.amqp.core.BindingBuilder;
import org.springframework.amqp.core.FanoutExchange;
import org.springframework.amqp.core.Message;
import org.springframework.amqp.core.MessageBuilder;
import org.springframework.amqp.core.MessageDeliveryMode;
import org.springframework.amqp.core.Queue;
import org.springframework.amqp.core.QueueBuilder;
import org.springframework.amqp.core.QueueInformation;
import org.springframework.amqp.rabbit.core.RabbitTemplate;
import org.springframework.amqp.rabbit.listener.SimpleMessageListenerContainer;
import org.springframework.core.task.SimpleAsyncTaskExecutor;
import org.springframework.stereotype.Component;

/**
 * Un échange « fanout » copie chaque message dans la file de chaque service ; un message traité sort de sa file.
 * Un message qui échoue va attendre dans une autre file, comme dans le service Order : les suivants passent.
 */
@Component
class RabbitMqBroker implements MessageBroker {

    /** L'échange sans nom range un message dans la file dont on lui donne le nom. */
    private static final String STRAIGHT_TO_QUEUE = "";
    private static final String RETRY_SUFFIX = ".retry";
    private static final String DEAD_LETTER_SUFFIX = ".dlq";
    private static final String RETRY_COUNT = "x-retry-count";
    private static final long CONFIRM_TIMEOUT_MS = 10_000;

    private final RabbitTemplate rabbitTemplate;
    private final AmqpAdmin admin;
    private final FanoutExchange orders = new FanoutExchange("orders" + RUN_SUFFIX);
    private final Map<String, SimpleMessageListenerContainer> readersByService = new ConcurrentHashMap<>();

    RabbitMqBroker(RabbitTemplate rabbitTemplate, AmqpAdmin admin) {
        this.rabbitTemplate = rabbitTemplate;
        this.admin = admin;
    }

    @PostConstruct
    void declareExchange() {
        admin.declareExchange(orders);
    }

    @Override
    public String name() {
        return "RabbitMQ";
    }

    @Override
    public void publish(OrderEvent event) {
        byte[] body = event.toJson().getBytes(StandardCharsets.UTF_8);
        sendAndConfirm(orders.getName(), "", MessageBuilder.withBody(body).build());
    }

    @Override
    public void startReaders(SimulatedService service, int readers) {
        String queue = queueOf(service);
        declareQueues(queue);

        var container = new SimpleMessageListenerContainer(rabbitTemplate.getConnectionFactory());
        container.setQueueNames(queue);
        container.setConcurrentConsumers(readers);
        // Un message pris à la fois : un lecteur occupé n'en retient pas d'autres. Order en prend 10 d'avance.
        container.setPrefetchCount(1);
        container.setTaskExecutor(new SimpleAsyncTaskExecutor(service.name() + "-"));
        container.setMessageListener(message -> handle(message, service, queue));
        container.start();
        readersByService.put(service.name(), container);
    }

    @Override
    public void stopReaders(SimulatedService service) {
        readersByService.remove(service.name()).stop();
    }

    @Override
    public long countSetAside(SimulatedService service) {
        QueueInformation deadLetterQueue = admin.getQueueInfo(queueOf(service) + DEAD_LETTER_SUFFIX);
        // Une file absente ne garde rien, et RabbitMQ ne prévient pas : il confirme aussi un message qu'il jette.
        return deadLetterQueue == null ? 0 : deadLetterQueue.getMessageCount();
    }

    @PreDestroy
    void stopAllReaders() {
        readersByService.values().forEach(SimpleMessageListenerContainer::stop);
    }

    private static String queueOf(SimulatedService service) {
        return service.name() + RUN_SUFFIX;
    }

    /** Sans effet sur ce qui existe déjà : un service qui revient retrouve sa file et ce qu'elle a gardé. */
    private void declareQueues(String queue) {
        Queue mainQueue = QueueBuilder.durable(queue).build();
        // Au bout de l'attente, RabbitMQ remet lui-même le message dans la file du service.
        Queue retryQueue = QueueBuilder.durable(queue + RETRY_SUFFIX)
                .ttl((int) RETRY_DELAY.toMillis())
                .deadLetterExchange(STRAIGHT_TO_QUEUE)
                .deadLetterRoutingKey(queue)
                .build();
        Queue deadLetterQueue = QueueBuilder.durable(queue + DEAD_LETTER_SUFFIX).build();

        admin.declareQueues(mainQueue, retryQueue, deadLetterQueue);
        admin.declareBinding(BindingBuilder.bind(mainQueue).to(orders));
    }

    /**
     * Finir sans erreur vaut accusé de réception : le message sort alors de la file. Il n'en sort donc qu'une fois
     * traité, ou une fois sa copie confirmée.
     */
    private void handle(Message message, SimulatedService service, String queue) {
        OrderEvent event = OrderEvent.fromJson(new String(message.getBody(), StandardCharsets.UTF_8));
        try {
            service.handle(event);
        } catch (RuntimeException failure) {
            int failures = countPastFailures(message) + 1;
            if (failures <= MAX_RETRIES) {
                copyTo(queue + RETRY_SUFFIX, message, failures);
            } else {
                copyTo(queue + DEAD_LETTER_SUFFIX, message, failures);
                service.setAside(event);
            }
        }
    }

    private static int countPastFailures(Message message) {
        Integer failures = message.getMessageProperties().getHeader(RETRY_COUNT);
        return failures == null ? 0 : failures;
    }

    private void copyTo(String queue, Message message, int failures) {
        Message copy = MessageBuilder.fromMessage(message)
                .setHeader(RETRY_COUNT, failures)
                // Un message reçu a perdu cette marque ; sans elle, la copie disparaîtrait si RabbitMQ redémarre.
                .setDeliveryMode(MessageDeliveryMode.PERSISTENT)
                .build();
        sendAndConfirm(STRAIGHT_TO_QUEUE, queue, copy);
    }

    private void sendAndConfirm(String exchange, String routingKey, Message message) {
        rabbitTemplate.invoke(channel -> {
            channel.send(exchange, routingKey, message);
            channel.waitForConfirmsOrDie(CONFIRM_TIMEOUT_MS);
            return null;
        });
    }
}
