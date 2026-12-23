package com.goodfood.brokercomparison;

import java.time.Duration;
import java.util.HashSet;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.Set;
import java.util.concurrent.Callable;
import java.util.concurrent.CyclicBarrier;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.Future;
import java.util.concurrent.TimeUnit;
import java.util.function.Consumer;
import java.util.function.IntPredicate;

import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.boot.CommandLineRunner;
import org.springframework.boot.ExitCodeGenerator;
import org.springframework.boot.SpringApplication;
import org.springframework.boot.autoconfigure.SpringBootApplication;

/**
 * Envoie les mêmes messages de la Saga à RabbitMQ et à Kafka, et montre côte à côte ce qu'ils deviennent.
 * Le premier argument choisit le scénario. Le programme rend 0 si chaque broker a fait ce qu'on attend de lui,
 * 1 sinon, 2 si le scénario n'existe pas.
 */
@SpringBootApplication
public class BrokerComparison implements CommandLineRunner, ExitCodeGenerator {

    private static final Logger LOG = LoggerFactory.getLogger(BrokerComparison.class);
    private static final String DELIVERY_CREATED = "DeliveryCreated";
    private static final String DELIVERY_COMPLETED = "DeliveryCompleted";
    private static final String FAILING_ORDER = "order-2";

    private final MessageBroker rabbitMq;
    private final MessageBroker kafka;
    private final TwoColumnOutput output;
    private final CyclicBarrier bothSidesReady;
    private int exitCode;

    BrokerComparison(RabbitMqBroker rabbitMq, KafkaBroker kafka) {
        this.rabbitMq = rabbitMq;
        this.kafka = kafka;
        this.output = new TwoColumnOutput(rabbitMq, kafka);
        this.bothSidesReady = new CyclicBarrier(2, output::startClock);
    }

    public static void main(String[] args) {
        System.exit(SpringApplication.exit(SpringApplication.run(BrokerComparison.class, args)));
    }

    @Override
    public int getExitCode() {
        return exitCode;
    }

    /** Dans un scénario, les deux brokers suivent les mêmes étapes ; seul change ce qu'on attend de chacun. */
    @Override
    public void run(String... args) throws Exception {
        Map<String, Callable<Boolean>> scenarios = new LinkedHashMap<>();
        scenarios.put("kept-messages", () -> sideBySide(
                "Un service arrêté retrouve-t-il ses messages ? Un service neuf voit-il les anciens ?",
                () -> keptMessages(rabbitMq, List.of("order-5")),
                () -> keptMessages(kafka, List.of("order-1", "order-2", "order-3", "order-4", "order-5"))));
        scenarios.put("failing-order", () -> sideBySide(
                "La commande 2 fait échouer le paiement à chaque essai : que deviennent les autres ?",
                () -> failingOrder(rabbitMq, List.of()),
                () -> failingOrder(kafka, List.of("order-3", "order-6"))));
        scenarios.put("four-readers", () -> sideBySide(
                "Quatre lecteurs pour un service : travaillent-ils tous ? Chaque commande garde-t-elle son ordre ?",
                () -> fourReaders(rabbitMq, 4, completedTooEarly -> completedTooEarly >= 1),
                () -> fourReaders(kafka, 3, completedTooEarly -> completedTooEarly == 0)));

        String name = args.length == 0 ? "" : args[0];
        if (scenarios.containsKey(name)) {
            System.out.println("Scénario " + name);
            exitCode = scenarios.get(name).call() ? 0 : 1;
        } else {
            System.out.println("Scénarios possibles : " + String.join(", ", scenarios.keySet()));
            exitCode = 2;
        }
    }

    /** payment traite une commande, s'arrête, en manque trois et revient. Puis un service neuf arrive : statistics. */
    private boolean keptMessages(MessageBroker broker, List<String> expectedByStatistics) throws Exception {
        SimulatedService payment = service("payment", broker, event -> { });
        output.write(broker, "payment démarre");
        broker.startReaders(payment, 1);
        placeOrders(broker, 1, 1);
        payment.waitFor(1);
        broker.stopReaders(payment);
        output.write(broker, "payment s'arrête");

        waitForOtherSide();
        placeOrders(broker, 2, 4);
        int missedOrders = 3;
        // Comme un pod recréé, payment revient sans aucun souvenir : seul le broker sait ce qu'il a déjà lu.
        SimulatedService restartedPayment = service("payment", broker, event -> { });
        output.write(broker, "payment revient");
        broker.startReaders(restartedPayment, 1);
        restartedPayment.waitFor(missedOrders);

        SimulatedService statistics = service("statistics", broker, event -> { });
        output.write(broker, "statistics arrive, c'est un service neuf");
        broker.startReaders(statistics, 1);
        // La commande 5 sert de témoin : un service qui l'a lue a eu le temps de lire tout ce qui la précède.
        placeOrders(broker, 5, 5);
        restartedPayment.waitFor(1);
        statistics.waitFor(expectedByStatistics.size());

        // Une commande perdue manquerait dans ces listes ; une commande relue y serait en trop.
        List<String> readByPayment = ordersReadBy(restartedPayment);
        List<String> readByStatistics = ordersReadBy(statistics);
        output.addToSummary(broker, "au retour : " + String.join(" ", readByPayment));
        output.addToSummary(broker, "service neuf : " + String.join(" ", readByStatistics));
        List<String> expectedByPayment = List.of("order-2", "order-3", "order-4", "order-5");
        return readByPayment.equals(expectedByPayment) && readByStatistics.equals(expectedByStatistics);
    }

    /** Plus de commandes que de lecteurs ; l'une d'elles échoue à chaque essai, puis est mise de côté. */
    private boolean failingOrder(MessageBroker broker, List<String> expectedToWait) throws Exception {
        int readers = 3;
        int orders = 9;
        SimulatedService payment = service("payment", broker, BrokerComparison::refuseFailingOrder);
        broker.startReaders(payment, readers);
        output.write(broker, readers + " lecteurs démarrés");

        waitForOtherSide();
        placeOrders(broker, 1, orders);
        boolean allFinished = payment.waitFor(orders);

        List<String> finishedOrders = payment.finished().stream().map(OrderEvent::orderId).toList();
        int setAsideAt = finishedOrders.indexOf(FAILING_ORDER);
        List<String> waitingOrders = finishedOrders.subList(setAsideAt + 1, finishedOrders.size());
        output.addToSummary(broker, "ont attendu la commande 2 : "
                + (waitingOrders.isEmpty() ? "aucune" : String.join(" ", waitingOrders)));

        int failures = payment.countFailures();
        long setAside = broker.countSetAside(payment);
        output.addToSummary(broker, "échecs de la commande 2 : " + failures);
        output.addToSummary(broker, "messages à part, d'après le broker : " + setAside);

        int expectedFailures = 1 + MessageBroker.MAX_RETRIES;
        int expectedSetAside = 1;
        return allFinished && waitingOrders.equals(expectedToWait)
                && failures == expectedFailures && setAside == expectedSetAside;
    }

    /** Pour chaque livraison, deux messages de suite : la création, longue à traiter, et la fin, courte. */
    private boolean fourReaders(MessageBroker broker, int expectedWorkingReaders, IntPredicate expectedTooEarly)
            throws Exception {
        int readers = 4;
        int deliveries = 6;
        SimulatedService saga = service("saga", broker, BrokerComparison::followDelivery);
        broker.startReaders(saga, readers);
        output.write(broker, readers + " lecteurs démarrés");

        waitForOtherSide();
        output.write(broker, "envoi de " + deliveries + " livraisons, création puis fin");
        for (int number = 1; number <= deliveries; number++) {
            broker.publish(OrderEvent.of(DELIVERY_CREATED, number));
            broker.publish(OrderEvent.of(DELIVERY_COMPLETED, number));
        }
        int messages = 2 * deliveries;
        boolean allFinished = saga.waitFor(messages);

        int workingReaders = saga.countWorkingReaders();
        int completedTooEarly = countCompletedBeforeCreated(saga.finished());
        output.addToSummary(broker, "lecteurs qui ont travaillé : " + workingReaders + " sur " + readers);
        output.addToSummary(broker, "terminées avant d'être créées : " + completedTooEarly + " sur " + deliveries);
        return allFinished && workingReaders == expectedWorkingReaders && expectedTooEarly.test(completedTooEarly);
    }

    private static void refuseFailingOrder(OrderEvent event) {
        if (event.orderId().equals(FAILING_ORDER)) {
            throw new IllegalStateException("Le paiement de cette commande échoue à chaque essai");
        }
    }

    private static void followDelivery(OrderEvent event) {
        boolean longWork = event.eventType().equals(DELIVERY_CREATED);
        try {
            Thread.sleep(longWork ? Duration.ofMillis(300) : Duration.ofMillis(10));
        } catch (InterruptedException stopped) {
            Thread.currentThread().interrupt();
            throw new IllegalStateException("Lecteur arrêté pendant son travail", stopped);
        }
    }

    /** Rangées par numéro : Kafka ne garde l'ordre que dans une partition, et ces commandes en occupent plusieurs. */
    private static List<String> ordersReadBy(SimulatedService service) {
        return service.finished().stream().map(OrderEvent::orderId).sorted().toList();
    }

    private static int countCompletedBeforeCreated(List<OrderEvent> finished) {
        Set<String> created = new HashSet<>();
        int completedTooEarly = 0;
        for (OrderEvent event : finished) {
            if (event.eventType().equals(DELIVERY_CREATED)) {
                created.add(event.orderId());
            } else if (!created.contains(event.orderId())) {
                completedTooEarly++;
            }
        }
        return completedTooEarly;
    }

    private void placeOrders(MessageBroker broker, int first, int last) {
        output.write(broker, first == last
                ? "envoi de la commande " + first
                : "envoi des commandes " + first + " à " + last);
        for (int number = first; number <= last; number++) {
            broker.publish(OrderEvent.of("OrderPlaced", number));
        }
    }

    private SimulatedService service(String name, MessageBroker broker, Consumer<OrderEvent> work) {
        return new SimulatedService(name, work, line -> output.write(broker, line));
    }

    /** Les deux colonnes partent ensemble : sinon, l'écran ferait croire à un écart de vitesse. */
    private void waitForOtherSide() throws Exception {
        bothSidesReady.await(60, TimeUnit.SECONDS);
    }

    /** Chaque broker a son thread : un broker lent ne retarde pas l'autre. */
    private boolean sideBySide(String question, Callable<Boolean> rabbitMqSide, Callable<Boolean> kafkaSide)
            throws Exception {
        output.printHeader(question);
        try (ExecutorService oneThreadPerSide = Executors.newFixedThreadPool(2)) {
            Future<Boolean> rabbitMqResult = oneThreadPerSide.submit(() -> runSide(rabbitMq, rabbitMqSide));
            Future<Boolean> kafkaResult = oneThreadPerSide.submit(() -> runSide(kafka, kafkaSide));
            boolean rabbitMqAsExpected = rabbitMqResult.get();
            boolean kafkaAsExpected = kafkaResult.get();
            output.printSummary();
            return rabbitMqAsExpected && kafkaAsExpected;
        }
    }

    /**
     * Un côté arrêté par une erreur n'a pas fait ce qu'on attend de lui. Après le départ commun, l'autre va au bout ;
     * avant, il attend une minute, puis s'arrête aussi.
     */
    private boolean runSide(MessageBroker broker, Callable<Boolean> side) {
        boolean asExpected = false;
        try {
            asExpected = side.call();
        } catch (Exception failure) {
            LOG.error("{} : scénario interrompu", broker.name(), failure);
        }
        output.addToSummary(broker, asExpected ? "comme attendu" : "PAS COMME ATTENDU");
        return asExpected;
    }
}
