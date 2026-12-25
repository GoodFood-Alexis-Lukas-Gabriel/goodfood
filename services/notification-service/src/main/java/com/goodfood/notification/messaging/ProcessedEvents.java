package com.goodfood.notification.messaging;

import java.util.LinkedHashSet;
import java.util.UUID;
import org.springframework.stereotype.Component;

/**
 * Les derniers messages traités, du plus ancien au plus récent. Gardés en mémoire : un redémarrage les oublie
 * (limite DL-45 du livret). Prévu pour un seul lecteur de la file (application.yaml, concurrency).
 */
@Component
public class ProcessedEvents {

    /** Environ 1 Mo de mémoire. Un doublon d'Order arrive peu après l'original : il est encore dans la liste. */
    private static final int CAPACITY = 10_000;

    private final LinkedHashSet<UUID> eventIds = new LinkedHashSet<>();

    public boolean contains(UUID eventId) {
        return eventIds.contains(eventId);
    }

    public void add(UUID eventId) {
        eventIds.add(eventId);
        if (eventIds.size() > CAPACITY) {
            eventIds.removeFirst();
        }
    }
}
