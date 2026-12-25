package com.goodfood.notification.events;

import java.time.Instant;
import java.util.Optional;
import java.util.UUID;
import tools.jackson.core.JacksonException;
import tools.jackson.databind.DeserializationFeature;
import tools.jackson.databind.JsonNode;
import tools.jackson.databind.json.JsonMapper;

/**
 * Les champs communs à tous les messages (contrat : apis/events/envelope.v1.schema.json).
 * Le contenu propre à chaque message reste en JSON, dans payload.
 */
public record MessageEnvelope(
        UUID eventId,
        String eventType,
        int eventVersion,
        String correlationId,
        UUID orderId,
        Instant occurredAt,
        JsonNode payload) {

    private static final int KNOWN_VERSION = 1;

    private static final UUID EMPTY_ID = new UUID(0, 0);

    /** Un champ absent ou null arrête la lecture. Un champ inconnu est ignoré : en ajouter un au contrat ne casse rien ici. */
    private static final JsonMapper JSON = JsonMapper.builder()
            .enable(
                    DeserializationFeature.FAIL_ON_MISSING_CREATOR_PROPERTIES,
                    DeserializationFeature.FAIL_ON_NULL_CREATOR_PROPERTIES)
            .build();

    /** Lit un message reçu. Refuse un JSON illisible, un champ manquant et une version inconnue. */
    public static MessageEnvelope read(byte[] body) {
        MessageEnvelope envelope = parse(body)
                .filter(MessageEnvelope::isComplete)
                .orElseThrow(() -> new MessageRejectedException("Enveloppe illisible ou incomplète"));
        if (envelope.eventVersion != KNOWN_VERSION) {
            throw new MessageRejectedException(
                    "Version %d de %s inconnue".formatted(envelope.eventVersion, envelope.eventType));
        }
        return envelope;
    }

    /** Lit le contenu propre à ce message. Refuse un champ manquant, comme pour l'enveloppe. */
    public <T> T payloadAs(Class<T> payloadType) {
        try {
            return JSON.treeToValue(payload, payloadType);
        } catch (JacksonException e) {
            throw new MessageRejectedException("Contenu de %s illisible ou incomplet".formatted(eventType));
        }
    }

    /** L'erreur de Jackson n'est pas gardée : elle recopie des morceaux du message. */
    private static Optional<MessageEnvelope> parse(byte[] body) {
        try {
            return Optional.ofNullable(JSON.readValue(body, MessageEnvelope.class));
        } catch (JacksonException e) {
            return Optional.empty();
        }
    }

    /** Une chaîne vide n'arrête pas la lecture : pour un identifiant, Jackson en fait un UUID rempli de zéros. */
    private boolean isComplete() {
        return !eventId.equals(EMPTY_ID)
                && !orderId.equals(EMPTY_ID)
                && !eventType.isEmpty()
                && !correlationId.isEmpty()
                && payload.isObject();
    }
}
