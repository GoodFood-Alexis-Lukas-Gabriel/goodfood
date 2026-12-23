package com.goodfood.brokercomparison;

import java.time.Instant;
import java.util.Collection;
import java.util.List;
import java.util.Map;
import java.util.concurrent.ConcurrentHashMap;
import java.util.stream.IntStream;

import jakarta.annotation.PostConstruct;
import jakarta.annotation.PreDestroy;
import org.apache.kafka.clients.consumer.Consumer;
import org.apache.kafka.common.TopicPartition;
import org.springframework.core.task.SimpleAsyncTaskExecutor;
import org.springframework.kafka.config.TopicBuilder;
import org.springframework.kafka.core.ConsumerFactory;
import org.springframework.kafka.core.KafkaAdmin;
import org.springframework.kafka.core.KafkaTemplate;
import org.springframework.kafka.listener.ConcurrentMessageListenerContainer;
import org.springframework.kafka.listener.ContainerProperties;
import org.springframework.kafka.listener.DeadLetterPublishingRecoverer;
import org.springframework.kafka.listener.DefaultErrorHandler;
import org.springframework.kafka.listener.MessageListener;
import org.springframework.stereotype.Component;
import org.springframework.util.backoff.FixedBackOff;

/**
 * Un seul journal (topic) pour tous les services : un message lu y reste. Il est coupé en partitions, et le numéro de
 * commande choisit la partition : les messages d'une commande restent dans l'ordre. Dans un service, une partition n'a
 * qu'un lecteur. Quand un message échoue, ce lecteur attend sur place : les suivants de la partition attendent aussi.
 */
@Component
class KafkaBroker implements MessageBroker {

    private static final int PARTITIONS = 3;

    private final KafkaTemplate<String, String> kafkaTemplate;
    private final ConsumerFactory<String, String> consumerFactory;
    private final KafkaAdmin admin;
    private final String topic = "orders" + RUN_SUFFIX;
    /** Le nom que Spring Kafka choisit lui-même pour le topic où il range les messages mis de côté. */
    private final String deadLetterTopic = topic + "-dlt";
    private final Map<String, ConcurrentMessageListenerContainer<String, String>> readersByService =
            new ConcurrentHashMap<>();

    KafkaBroker(KafkaTemplate<String, String> kafkaTemplate, ConsumerFactory<String, String> consumerFactory,
            KafkaAdmin admin) {
        this.kafkaTemplate = kafkaTemplate;
        this.consumerFactory = consumerFactory;
        this.admin = admin;
    }

    /** Un message mis de côté garde son numéro de partition : il en faut autant dans les deux topics. */
    @PostConstruct
    void createTopics() {
        admin.createOrModifyTopics(
                TopicBuilder.name(topic).partitions(PARTITIONS).replicas(1).build(),
                TopicBuilder.name(deadLetterTopic).partitions(PARTITIONS).replicas(1).build());
    }

    @Override
    public String name() {
        return "Kafka";
    }

    @Override
    public void publish(OrderEvent event) {
        kafkaTemplate.send(topic, event.orderId(), event.toJson()).join();
    }

    @Override
    public void startReaders(SimulatedService service, int readers) throws InterruptedException {
        MessageListener<String, String> listener = message -> service.handle(OrderEvent.fromJson(message.value()));
        var settings = new ContainerProperties(topic);
        settings.setGroupId(service.name() + RUN_SUFFIX);
        // La position du groupe est gardée après chaque message traité, et non après tout un lot.
        settings.setAckMode(ContainerProperties.AckMode.RECORD);
        settings.setListenerTaskExecutor(new SimpleAsyncTaskExecutor(service.name() + "-"));
        settings.setMessageListener(listener);

        var container = new ConcurrentMessageListenerContainer<>(consumerFactory, settings);
        container.setConcurrency(readers);
        container.setCommonErrorHandler(retryThenSetAside(service));
        container.start();
        readersByService.put(service.name(), container);
        waitForPartitions(container, readers);
    }

    @Override
    public void stopReaders(SimulatedService service) {
        readersByService.remove(service.name()).stop();
    }

    /**
     * Le topic de mise de côté est commun à tous les services, mais dans un scénario un seul y met des messages. La fin
     * de chaque partition dit combien elle en a reçu.
     */
    @Override
    public long countSetAside(SimulatedService service) {
        List<TopicPartition> partitions = IntStream.range(0, PARTITIONS)
                .mapToObj(number -> new TopicPartition(deadLetterTopic, number))
                .toList();
        try (Consumer<String, String> reader = consumerFactory.createConsumer()) {
            return reader.endOffsets(partitions).values().stream().mapToLong(Long::longValue).sum();
        }
    }

    @PreDestroy
    void stopAllReaders() {
        readersByService.values().forEach(ConcurrentMessageListenerContainer::stop);
    }

    /** Les nouveaux essais de base de Spring Kafka : entre deux essais, le lecteur dort et garde sa partition. */
    private DefaultErrorHandler retryThenSetAside(SimulatedService service) {
        var copyToDeadLetterTopic = new DeadLetterPublishingRecoverer(kafkaTemplate);
        return new DefaultErrorHandler((message, failure) -> {
            copyToDeadLetterTopic.accept(message, failure);
            service.setAside(OrderEvent.fromJson((String) message.value()));
        }, new FixedBackOff(RETRY_DELAY.toMillis(), MAX_RETRIES));
    }

    /** Kafka refait le partage à chaque lecteur qui arrive : on n'envoie rien tant qu'il n'est pas fini. */
    private static void waitForPartitions(ConcurrentMessageListenerContainer<?, ?> container, int readers)
            throws InterruptedException {
        Instant deadline = Instant.now().plusSeconds(30);
        while (!isAssignmentDone(container, readers)) {
            if (Instant.now().isAfter(deadline)) {
                throw new IllegalStateException("Les lecteurs de Kafka ne sont pas tous prêts après 30 s");
            }
            Thread.sleep(100);
        }
    }

    /** Tous les lecteurs doivent être là, même un lecteur en trop, qui n'aura pas de partition. */
    private static boolean isAssignmentDone(ConcurrentMessageListenerContainer<?, ?> container, int readers) {
        Collection<Collection<TopicPartition>> partitionsByReader = container.getAssignmentsByClientId().values();
        long readersWithPartition = partitionsByReader.stream().filter(partitions -> !partitions.isEmpty()).count();
        return partitionsByReader.size() == readers && readersWithPartition == Math.min(readers, PARTITIONS);
    }
}
