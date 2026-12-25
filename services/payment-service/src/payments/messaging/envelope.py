"""Enveloppe commune des messages RabbitMQ (contrat : apis/events/envelope.v1.schema.json)."""

import json
from dataclasses import dataclass
from datetime import datetime
from decimal import Decimal
from uuid import UUID

CORRELATION_ID_MAX_LENGTH = 100
# Limite d'une propriété AMQP. Au-delà, la réponse ne pourrait pas être publiée et bloquerait les suivantes.
AMQP_PROPERTY_MAX_BYTES = 255


class UnprocessableMessageError(Exception):
    """Le message ne pourra jamais être traité : inutile de réessayer. La raison ne reprend pas son contenu."""


@dataclass(frozen=True)
class MessageEnvelope:
    event_id: UUID
    event_type: str
    event_version: int
    correlation_id: str
    order_id: UUID
    occurred_at: datetime
    payload: dict

    @classmethod
    def from_body(cls, body: bytes) -> "MessageEnvelope":
        """Lit un message reçu. Lève `UnprocessableMessageError` si ce n'est pas une enveloppe complète."""
        try:
            # Decimal : un montant lu en float perdrait en précision.
            content = json.loads(body, parse_float=Decimal)
            envelope = cls(
                event_id=UUID(content["eventId"]),
                event_type=content["eventType"],
                event_version=content["eventVersion"],
                correlation_id=content["correlationId"],
                order_id=UUID(content["orderId"]),
                occurred_at=datetime.fromisoformat(content["occurredAt"]),
                payload=content["payload"],
            )
        except (ValueError, KeyError, TypeError, AttributeError, RecursionError) as error:
            raise UnprocessableMessageError("Enveloppe illisible ou incomplète") from error

        if not is_valid_correlation_id(envelope.correlation_id) or not isinstance(envelope.payload, dict):
            raise UnprocessableMessageError("Enveloppe invalide")
        return envelope

    def to_json(self) -> dict:
        return {
            "eventId": str(self.event_id),
            "eventType": self.event_type,
            "eventVersion": self.event_version,
            "correlationId": self.correlation_id,
            "orderId": str(self.order_id),
            "occurredAt": self.occurred_at.isoformat(),
            "payload": self.payload,
        }


def is_valid_correlation_id(value: object) -> bool:
    return (
        isinstance(value, str)
        and 0 < len(value) <= CORRELATION_ID_MAX_LENGTH
        and value.isprintable()
        and len(value.encode()) <= AMQP_PROPERTY_MAX_BYTES
    )
