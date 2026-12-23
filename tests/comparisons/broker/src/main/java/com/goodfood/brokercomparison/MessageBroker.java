package com.goodfood.brokercomparison;

import java.time.Duration;
import java.time.LocalTime;
import java.time.format.DateTimeFormatter;

/** Ce que les scénarios demandent à un broker. RabbitMQ et Kafka y répondent chacun à leur façon. */
interface MessageBroker {

    /** Nouveaux essais avant la mise de côté : autant que le service Order. */
    int MAX_RETRIES = 3;

    /** Attente entre deux essais. Order attend 5 s ; avec 2 s, la mise de côté arrive à 6 s au lieu de 15. */
    Duration RETRY_DELAY = Duration.ofSeconds(2);

    /** L'heure, à la fin du nom des files, topics et groupes : un passage ne retrouve rien du précédent. */
    String RUN_SUFFIX = LocalTime.now().format(DateTimeFormatter.ofPattern("-HHmmss"));

    String name();

    /** Rend la main une fois que le broker a confirmé qu'il a reçu le message. */
    void publish(OrderEvent event);

    /** Démarre des lecteurs du service, comme autant de pods, et rend la main quand ils reçoivent les messages. */
    void startReaders(SimulatedService service, int readers) throws InterruptedException;

    void stopReaders(SimulatedService service);

    /** Combien de messages du service sont à part. C'est le broker qui répond, pas le compte de notre programme. */
    long countSetAside(SimulatedService service);
}
