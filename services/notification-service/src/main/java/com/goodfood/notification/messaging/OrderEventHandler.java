package com.goodfood.notification.messaging;

import com.goodfood.notification.events.MessageEnvelope;
import com.goodfood.notification.events.MessageRejectedException;
import java.util.Set;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.stereotype.Component;

/** Traite un message lisible, une seule fois. Une exception veut dire qu'il n'est pas traité. */
@Component
public class OrderEventHandler {

    /** Ce qu'un message est devenu : l'étiquette « outcome » de la métrique, en minuscules. */
    public enum Outcome {
        APPLIED,
        ALREADY_DONE,
        RETRIED,
        DEAD_LETTERED
    }

    private static final Logger log = LoggerFactory.getLogger(OrderEventHandler.class);

    private static final Set<String> KNOWN_EVENT_TYPES = Set.of("OrderPlaced");

    private final ProcessedEvents processedEvents;

    OrderEventHandler(ProcessedEvents processedEvents) {
        this.processedEvents = processedEvents;
    }

    public Set<String> knownEventTypes() {
        return KNOWN_EVENT_TYPES;
    }

    public Outcome handle(MessageEnvelope envelope) {
        if (processedEvents.contains(envelope.eventId())) {
            log.info("Message {} déjà traité : ignoré", envelope.eventId());
            return Outcome.ALREADY_DONE;
        }
        if (!KNOWN_EVENT_TYPES.contains(envelope.eventType())) {
            throw new MessageRejectedException("Type de message inconnu : " + envelope.eventType());
        }
        log.info("Commande {} reçue", envelope.orderId());
        // Noté en dernier : si le traitement échoue, le nouvel essai doit le refaire.
        processedEvents.add(envelope.eventId());
        return Outcome.APPLIED;
    }
}
