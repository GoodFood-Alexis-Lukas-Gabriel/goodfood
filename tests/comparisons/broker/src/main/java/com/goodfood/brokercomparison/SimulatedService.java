package com.goodfood.brokercomparison;

import java.util.ArrayList;
import java.util.HashSet;
import java.util.List;
import java.util.Set;
import java.util.concurrent.Semaphore;
import java.util.concurrent.TimeUnit;
import java.util.function.Consumer;

/**
 * Un service de l'appli, réduit à ce que la comparaison regarde : quel lecteur a traité quel message, et dans quel
 * ordre. Les deux brokers appellent ce même code.
 */
class SimulatedService {

    private final String name;
    private final Consumer<OrderEvent> work;
    private final Consumer<String> screen;

    /** Les messages traités ou mis de côté, dans l'ordre où ils l'ont été. */
    private final List<OrderEvent> finished = new ArrayList<>();
    private final Set<String> workingReaders = new HashSet<>();
    private int failures;
    /** Un jeton par message fini : waitFor attend d'en avoir ramassé assez. */
    private final Semaphore finishedTokens = new Semaphore(0);

    SimulatedService(String name, Consumer<OrderEvent> work, Consumer<String> screen) {
        this.name = name;
        this.work = work;
        this.screen = screen;
    }

    String name() {
        return name;
    }

    /** Appelé par le broker, dans le thread d'un lecteur. L'exception lui dit que le message a échoué. */
    void handle(OrderEvent event) {
        try {
            work.accept(event);
        } catch (RuntimeException failure) {
            fail(event);
            throw failure;
        }
        finish(event, "traité");
    }

    /** Appelé par le broker quand il renonce : le message est rangé à part, aucun lecteur ne le reverra. */
    void setAside(OrderEvent event) {
        finish(event, "mis de côté");
    }

    /** Attend que des messages de plus soient traités ou mis de côté. Rend faux s'ils ne le sont pas en 30 s. */
    boolean waitFor(int messages) throws InterruptedException {
        return finishedTokens.tryAcquire(messages, 30, TimeUnit.SECONDS);
    }

    synchronized List<OrderEvent> finished() {
        return List.copyOf(finished);
    }

    synchronized int countWorkingReaders() {
        return workingReaders.size();
    }

    /** Un message qui échoue quatre fois compte pour quatre. */
    synchronized int countFailures() {
        return failures;
    }

    private synchronized void fail(OrderEvent event) {
        failures++;
        show(event, "échoue");
    }

    /** Un seul lecteur à la fois passe ici : l'ordre affiché est celui que le contrôle relira. */
    private synchronized void finish(OrderEvent event, String outcome) {
        finished.add(event);
        workingReaders.add(readerName());
        show(event, outcome);
        finishedTokens.release();
    }

    private void show(OrderEvent event, String outcome) {
        screen.accept(readerName() + " : " + event.eventType() + " " + event.orderId() + " " + outcome);
    }

    /** Chaque lecteur a son thread, nommé comme un pod : payment-1, payment-2… */
    private static String readerName() {
        return Thread.currentThread().getName();
    }
}
