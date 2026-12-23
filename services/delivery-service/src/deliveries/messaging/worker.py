"""Boucle de messagerie : lit les demandes de la Saga et publie les événements, sur une seule connexion."""

import logging
from threading import Event

import pika
from django.conf import settings
from pika.adapters.blocking_connection import BlockingChannel
from pika.exceptions import AMQPError
from pymongo.errors import ConnectionFailure, PyMongoError

from deliveries.database import delivery_store
from deliveries.delivery import DeliveryRequest
from deliveries.messaging.create_delivery import read_create_delivery
from deliveries.messaging.envelope import UnprocessableMessageError
from deliveries.messaging.publisher import publish_delivery_failed, publish_pending_events
from deliveries.messaging.topology import (
    COMMANDS_QUEUE,
    DEAD_LETTER_EXCHANGE,
    DEAD_LETTER_QUEUE,
    DEFAULT_EXCHANGE,
    ERROR_HEADER,
    RETRY_COUNT_HEADER,
    RETRY_QUEUE,
    declare_topology,
)
from deliveries.metrics import MESSAGES_HANDLED

logger = logging.getLogger(__name__)

RECONNECT_DELAY_SECONDS = 5
# Sans nouveau message, délai entre deux regards sur les événements à publier et sur la demande d'arrêt.
IDLE_CHECK_SECONDS = 1


def run_messaging(stop_requested: Event) -> None:
    """Tourne jusqu'à `stop_requested`. Se reconnecte si le broker ou la base tombe."""
    while not stop_requested.is_set():
        try:
            with pika.BlockingConnection(pika.URLParameters(settings.RABBITMQ_URL)) as connection:
                serve(connection.channel(), stop_requested)
        except (AMQPError, PyMongoError, OSError) as error:
            # Le type seulement : le texte de l'erreur peut contenir une adresse de connexion.
            logger.warning(
                "Broker ou base injoignable (%s), nouvel essai dans %s s", type(error).__name__, RECONNECT_DELAY_SECONDS
            )
            stop_requested.wait(RECONNECT_DELAY_SECONDS)


def serve(channel: BlockingChannel, stop_requested: Event) -> None:
    declare_topology(channel, settings.RABBITMQ_RETRY_DELAY_MS)
    # Publier attend la confirmation du broker : un message n'est acquitté qu'une fois sa copie ou sa réponse en sûreté.
    channel.confirm_delivery()
    # Un message à la fois : les suivants restent disponibles pour les autres pods.
    channel.basic_qos(prefetch_count=1)
    logger.info("Lecture de %s démarrée", COMMANDS_QUEUE)

    for delivery, properties, body in channel.consume(COMMANDS_QUEUE, inactivity_timeout=IDLE_CHECK_SECONDS):
        message_received = delivery is not None
        if message_received:
            process_message(channel, properties, body)
            channel.basic_ack(delivery.delivery_tag)
        publish_pending_events(channel, delivery_store())
        if stop_requested.is_set():
            return


def process_message(channel: BlockingChannel, properties: pika.BasicProperties, body: bytes) -> None:
    """
    Crée la mission demandée. En cas d'échec, recopie le message dans `.retry` ou `.dlq`, ou répond `DeliveryFailed`.
    Dans tous les cas, le message peut ensuite être acquitté.
    """
    try:
        request = read_create_delivery(body)
    except UnprocessableMessageError as error:
        logger.error("Message mis en DLQ (%s) : %s", DEAD_LETTER_QUEUE, error)
        republish(channel, DEAD_LETTER_EXCHANGE, DEAD_LETTER_QUEUE, properties, body, {ERROR_HEADER: str(error)})
        MESSAGES_HANDLED.labels("dead_lettered").inc()
        return

    try:
        was_created = delivery_store().create(request)
    except Exception as error:
        retry_or_give_up(channel, properties, body, request, error)
        return
    MESSAGES_HANDLED.labels("applied" if was_created else "already_done").inc()
    logger.info(
        "Demande %s %s (commande %s, corrélation %s)",
        request.request_id,
        "traitée" if was_created else "déjà traitée : ignorée",
        request.order_id,
        request.correlation_id,
    )


def retry_or_give_up(
    channel: BlockingChannel,
    properties: pika.BasicProperties,
    body: bytes,
    request: DeliveryRequest,
    error: Exception,
) -> None:
    retry_count = retry_count_of(properties)
    database_unavailable = isinstance(error, ConnectionFailure)
    logger.warning(
        "Échec passager (%s), essai %s sur %s",
        type(error).__name__,
        retry_count + 1,
        settings.RABBITMQ_MAX_RETRIES + 1,
        # Une panne de la base est attendue, et son texte contient son adresse. Pour le reste, la trace aide à trouver
        # la cause.
        exc_info=None if database_unavailable else error,
    )
    if retry_count < settings.RABBITMQ_MAX_RETRIES:
        republish(channel, DEFAULT_EXCHANGE, RETRY_QUEUE, properties, body, {RETRY_COUNT_HEADER: retry_count + 1})
        MESSAGES_HANDLED.labels("retried").inc()
        return

    reason = "DATABASE_UNAVAILABLE" if database_unavailable else "INTERNAL_ERROR"
    publish_delivery_failed(channel, request, reason)
    MESSAGES_HANDLED.labels("failed").inc()
    logger.error("Mission impossible à créer (%s) pour la commande %s", reason, request.order_id)


def retry_count_of(properties: pika.BasicProperties) -> int:
    retry_count = (properties.headers or {}).get(RETRY_COUNT_HEADER)
    return retry_count if isinstance(retry_count, int) else 0


def republish(
    channel: BlockingChannel,
    exchange: str,
    routing_key: str,
    properties: pika.BasicProperties,
    body: bytes,
    added_headers: dict[str, str | int],
) -> None:
    properties.headers = {**(properties.headers or {}), **added_headers}
    # mandatory : si la file n'existe plus, une erreur est levée au lieu de perdre le message.
    channel.basic_publish(exchange, routing_key, body, properties, mandatory=True)
