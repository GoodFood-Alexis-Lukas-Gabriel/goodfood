package com.goodfood.brokercomparison;

import java.time.Instant;
import java.util.UUID;

import tools.jackson.databind.json.JsonMapper;

/**
 * L'enveloppe commune des messages de la Saga. Elle n'a pas de contenu : la comparaison regarde ce que devient
 * un message, pas ce qu'il dit.
 */
record OrderEvent(UUID eventId, String eventType, int eventVersion, String correlationId, String orderId,
        Instant occurredAt) {

    private static final JsonMapper JSON = JsonMapper.shared();

    static OrderEvent of(String eventType, int orderNumber) {
        String orderId = "order-" + orderNumber;
        return new OrderEvent(UUID.randomUUID(), eventType, 1, "saga-" + orderId, orderId, Instant.now());
    }

    String toJson() {
        return JSON.writeValueAsString(this);
    }

    static OrderEvent fromJson(String json) {
        return JSON.readValue(json, OrderEvent.class);
    }
}
