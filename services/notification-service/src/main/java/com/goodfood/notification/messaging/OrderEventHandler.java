package com.goodfood.notification.messaging;

import com.goodfood.notification.email.EmailSender;
import com.goodfood.notification.email.OrderEmail;
import com.goodfood.notification.events.MessageEnvelope;
import com.goodfood.notification.events.MessageRejectedException;
import java.util.List;
import java.util.Map;
import java.util.Set;
import java.util.function.Function;
import java.util.stream.Collectors;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.stereotype.Component;

/** Envoie l'e-mail qui correspond à un message lisible, une seule fois. Une exception veut dire qu'il n'est pas traité. */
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

    private final ProcessedEvents processedEvents;
    private final EmailSender emailSender;
    private final Map<String, OrderEmail> emailsByEventType;

    OrderEventHandler(ProcessedEvents processedEvents, EmailSender emailSender, List<OrderEmail> emails) {
        this.processedEvents = processedEvents;
        this.emailSender = emailSender;
        this.emailsByEventType = emails.stream()
                .collect(Collectors.toUnmodifiableMap(OrderEmail::eventType, Function.identity()));
    }

    public Set<String> knownEventTypes() {
        return emailsByEventType.keySet();
    }

    public Outcome handle(MessageEnvelope envelope) {
        if (processedEvents.contains(envelope.eventId())) {
            log.info("Message {} déjà traité : ignoré", envelope.eventId());
            return Outcome.ALREADY_DONE;
        }
        OrderEmail email = emailsByEventType.get(envelope.eventType());
        if (email == null) {
            throw new MessageRejectedException("Type de message inconnu : " + envelope.eventType());
        }
        emailSender.send(envelope.eventId(), email.subject(), email.html(envelope));
        // Noté en dernier : si l'envoi échoue, le nouvel essai doit le refaire.
        processedEvents.add(envelope.eventId());
        return Outcome.APPLIED;
    }
}
