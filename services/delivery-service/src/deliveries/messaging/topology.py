"""Exchanges et files RabbitMQ de Delivery Service (contrat : apis/asyncapi/delivery-service.v1.yaml)."""

from pika.adapters.blocking_connection import BlockingChannel

EVENTS_EXCHANGE = "goodfood.events"
COMMANDS_EXCHANGE = "goodfood.commands"
DEAD_LETTER_EXCHANGE = "goodfood.dlx"
# L'exchange par défaut de RabbitMQ : la routing key y est le nom de la file.
DEFAULT_EXCHANGE = ""

COMMANDS_QUEUE = "delivery-service.commands"
RETRY_QUEUE = f"{COMMANDS_QUEUE}.retry"
DEAD_LETTER_QUEUE = f"{COMMANDS_QUEUE}.dlq"

CREATE_DELIVERY_KEY = "delivery.create"
EVENT_ROUTING_KEYS = {
    "DeliveryCreated": "delivery.created",
    "DeliveryFailed": "delivery.failed",
    "DeliveryPickedUp": "delivery.picked-up",
    "DeliveryCompleted": "delivery.completed",
}

RETRY_COUNT_HEADER = "x-retry-count"
ERROR_HEADER = "x-error"


def declare_topology(channel: BlockingChannel, retry_delay_ms: int) -> None:
    """
    Crée ce qui manque. RabbitMQ refuse une file déjà créée avec d'autres réglages : pour changer le délai
    entre deux essais, supprimer d'abord la file `.retry`, une fois vide.
    """
    channel.exchange_declare(EVENTS_EXCHANGE, "topic", durable=True)
    channel.exchange_declare(COMMANDS_EXCHANGE, "direct", durable=True)
    channel.exchange_declare(DEAD_LETTER_EXCHANGE, "direct", durable=True)

    channel.queue_declare(
        COMMANDS_QUEUE,
        durable=True,
        arguments={
            "x-dead-letter-exchange": DEAD_LETTER_EXCHANGE,
            "x-dead-letter-routing-key": DEAD_LETTER_QUEUE,
        },
    )
    channel.queue_bind(COMMANDS_QUEUE, COMMANDS_EXCHANGE, CREATE_DELIVERY_KEY)

    # Attente avant un nouvel essai : le message y expire, puis revient dans la file principale.
    channel.queue_declare(
        RETRY_QUEUE,
        durable=True,
        arguments={
            "x-message-ttl": retry_delay_ms,
            "x-dead-letter-exchange": DEFAULT_EXCHANGE,
            "x-dead-letter-routing-key": COMMANDS_QUEUE,
        },
    )

    channel.queue_declare(DEAD_LETTER_QUEUE, durable=True)
    channel.queue_bind(DEAD_LETTER_QUEUE, DEAD_LETTER_EXCHANGE, DEAD_LETTER_QUEUE)
