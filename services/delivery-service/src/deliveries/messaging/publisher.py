"""Publie les événements de Delivery Service. Le canal doit être en mode confirmation."""

import json
from datetime import UTC, datetime
from uuid import uuid5

import pika
from pika.adapters.blocking_connection import BlockingChannel

from deliveries.delivery import DeliveryRequest
from deliveries.delivery_store import DeliveryStore
from deliveries.messaging.envelope import MessageEnvelope
from deliveries.messaging.topology import EVENT_ROUTING_KEYS, EVENTS_EXCHANGE
from deliveries.metrics import MESSAGES_PUBLISHED


def publish_pending_events(channel: BlockingChannel, store: DeliveryStore) -> None:
    """
    Publie les événements enregistrés avec les missions. Un événement n'est retiré qu'une fois reçu par le broker :
    après une coupure, ou si deux pods publient ensemble, il peut partir en double, avec le même `eventId`.
    """
    for event in store.list_pending_events():
        publish(
            channel,
            MessageEnvelope(
                event_id=event.event_id,
                event_type=event.event_type,
                event_version=1,
                correlation_id=event.correlation_id,
                order_id=event.order_id,
                occurred_at=event.occurred_at,
                payload=event.payload,
            ),
        )
        store.mark_published(event)


def publish_delivery_failed(channel: BlockingChannel, request: DeliveryRequest, reason: str) -> None:
    """Annonce que la mission ne peut pas être créée. Publié sans passer par la base, qui est peut-être en panne."""
    publish(
        channel,
        MessageEnvelope(
            # Toujours le même pour une demande : si elle est relue après un arrêt brutal, la Saga reconnaît le doublon.
            event_id=uuid5(request.request_id, "DeliveryFailed"),
            event_type="DeliveryFailed",
            event_version=1,
            correlation_id=request.correlation_id,
            order_id=request.order_id,
            occurred_at=datetime.now(UTC),
            payload={"reason": reason},
        ),
    )


def publish(channel: BlockingChannel, event: MessageEnvelope) -> None:
    channel.basic_publish(
        EVENTS_EXCHANGE,
        EVENT_ROUTING_KEYS[event.event_type],
        json.dumps(event.to_json(), ensure_ascii=False).encode(),
        pika.BasicProperties(
            message_id=str(event.event_id),
            type=event.event_type,
            correlation_id=event.correlation_id,
            content_type="application/json",
            content_encoding="utf-8",
            delivery_mode=pika.DeliveryMode.Persistent,
            timestamp=int(event.occurred_at.timestamp()),
        ),
    )
    MESSAGES_PUBLISHED.labels(event.event_type).inc()
