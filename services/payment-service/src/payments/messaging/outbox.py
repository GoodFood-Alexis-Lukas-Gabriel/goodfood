import json

import pika
from django.db import transaction
from django.utils import timezone
from pika.adapters.blocking_connection import BlockingChannel

from payments.messaging.topology import EVENTS_EXCHANGE
from payments.metrics import MESSAGES_PUBLISHED
from payments.models import OutboxMessage

BATCH_SIZE = 20


@transaction.atomic
def publish_pending_messages(channel: BlockingChannel) -> None:
    """
    Publie les réponses en attente. Le canal doit être en mode confirmation : une réponse n'est marquée publiée
    qu'une fois reçue par le broker. Si la publication échoue, rien n'est marqué et tout le lot repartira : la Saga
    peut donc recevoir un message en double.
    """
    # skip_locked : deux pods ne publient pas le même lot.
    pending_messages = (
        OutboxMessage.objects.select_for_update(skip_locked=True)
        .filter(published_at__isnull=True)
        .order_by("created_at")[:BATCH_SIZE]
    )
    for message in pending_messages:
        channel.basic_publish(
            EVENTS_EXCHANGE,
            message.routing_key,
            json.dumps(message.body, ensure_ascii=False).encode(),
            pika.BasicProperties(
                message_id=str(message.id),
                type=message.body["eventType"],
                correlation_id=message.body["correlationId"],
                content_type="application/json",
                content_encoding="utf-8",
                delivery_mode=pika.DeliveryMode.Persistent,
                timestamp=int(message.created_at.timestamp()),
            ),
        )
        MESSAGES_PUBLISHED.labels(message.body["eventType"]).inc()
        message.published_at = timezone.now()
        message.save(update_fields=["published_at"])
