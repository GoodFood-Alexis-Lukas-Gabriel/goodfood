"""Boucle de messagerie : lit les demandes de la Saga et publie les réponses, sur une seule connexion."""

import logging
from threading import Event

import pika
from django.conf import settings
from django.db import Error as DjangoDatabaseError
from django.db import close_old_connections
from pika.adapters.blocking_connection import BlockingChannel
from pika.exceptions import AMQPError

from payments.messaging.envelope import UnprocessableMessageError
from payments.messaging.outbox import publish_pending_messages
from payments.messaging.payment_commands import ProviderUnavailableError, handle_payment_command
from payments.messaging.topology import (
    COMMANDS_QUEUE,
    DEAD_LETTER_EXCHANGE,
    DEAD_LETTER_QUEUE,
    DEFAULT_EXCHANGE,
    ERROR_HEADER,
    RETRY_COUNT_HEADER,
    RETRY_QUEUE,
    declare_topology,
)
from payments.metrics import MESSAGES_HANDLED
from payments.providers import PaymentProvider

logger = logging.getLogger(__name__)

RECONNECT_DELAY_SECONDS = 5
# Sans nouveau message, délai entre deux regards sur l'outbox et sur la demande d'arrêt.
IDLE_CHECK_SECONDS = 1


def run_messaging(provider: PaymentProvider, stop_requested: Event) -> None:
    """Tourne jusqu'à `stop_requested`. Se reconnecte si le broker ou la base tombe."""
    while not stop_requested.is_set():
        try:
            with pika.BlockingConnection(pika.URLParameters(settings.RABBITMQ_URL)) as connection:
                serve(connection.channel(), provider, stop_requested)
        except (AMQPError, DjangoDatabaseError, OSError) as error:
            # Le type seulement : le texte de l'erreur peut contenir une adresse de connexion.
            logger.warning(
                "Broker ou base injoignable (%s), nouvel essai dans %s s", type(error).__name__, RECONNECT_DELAY_SECONDS
            )
            stop_requested.wait(RECONNECT_DELAY_SECONDS)


def serve(channel: BlockingChannel, provider: PaymentProvider, stop_requested: Event) -> None:
    declare_topology(channel, settings.RABBITMQ_RETRY_DELAY_MS)
    # Publier attend la confirmation du broker : un message recopié n'est acquitté qu'une fois sa copie en sûreté.
    channel.confirm_delivery()
    # Un message à la fois : les suivants restent disponibles pour les autres pods.
    channel.basic_qos(prefetch_count=1)
    logger.info("Lecture de %s démarrée", COMMANDS_QUEUE)

    for delivery, properties, body in channel.consume(COMMANDS_QUEUE, inactivity_timeout=IDLE_CHECK_SECONDS):
        # Remplace une connexion PostgreSQL coupée ; Django ne le fait seul que pour les requêtes HTTP.
        close_old_connections()
        message_received = delivery is not None
        if message_received:
            process_message(channel, properties, body, provider)
            channel.basic_ack(delivery.delivery_tag)
        publish_pending_messages(channel)
        if stop_requested.is_set():
            return


def process_message(
    channel: BlockingChannel, properties: pika.BasicProperties, body: bytes, provider: PaymentProvider
) -> None:
    """Traite le message ou le recopie dans `.retry` ou `.dlq`. Dans tous les cas, il peut ensuite être acquitté."""
    retry_count = retry_count_of(properties)
    is_last_attempt = retry_count >= settings.RABBITMQ_MAX_RETRIES
    try:
        was_applied = handle_payment_command(body, provider, is_last_attempt)
        MESSAGES_HANDLED.labels("applied" if was_applied else "already_done").inc()
    except UnprocessableMessageError as error:
        move_to_dead_letters(channel, properties, body, str(error))
    except Exception as error:
        # Une panne du prestataire est attendue ; pour le reste, la trace aide à trouver la cause.
        logger.warning(
            "Échec passager (%s), essai %s sur %s",
            type(error).__name__,
            retry_count + 1,
            settings.RABBITMQ_MAX_RETRIES + 1,
            exc_info=not isinstance(error, ProviderUnavailableError),
        )
        if is_last_attempt:
            move_to_dead_letters(channel, properties, body, type(error).__name__)
        else:
            republish(channel, DEFAULT_EXCHANGE, RETRY_QUEUE, properties, body, {RETRY_COUNT_HEADER: retry_count + 1})
            MESSAGES_HANDLED.labels("retried").inc()


def retry_count_of(properties: pika.BasicProperties) -> int:
    retry_count = (properties.headers or {}).get(RETRY_COUNT_HEADER)
    return retry_count if isinstance(retry_count, int) else 0


def move_to_dead_letters(channel: BlockingChannel, properties: pika.BasicProperties, body: bytes, reason: str) -> None:
    logger.error("Message mis en DLQ (%s) : %s", DEAD_LETTER_QUEUE, reason)
    republish(channel, DEAD_LETTER_EXCHANGE, DEAD_LETTER_QUEUE, properties, body, {ERROR_HEADER: reason})
    MESSAGES_HANDLED.labels("dead_lettered").inc()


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
