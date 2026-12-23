"""Lit `CreateDelivery`, la demande de livraison envoyée par la Saga."""

from uuid import UUID

from deliveries.delivery import DeliveryRequest
from deliveries.messaging.envelope import MessageEnvelope, UnprocessableMessageError

PAYLOAD_FIELDS = {"customerId", "restaurantId", "restaurantName", "pickupAddress", "deliveryAddress"}
RESTAURANT_NAME_MAX_LENGTH = 120

# Longueurs minimale et maximale (contrat : apis/events/address.v1.schema.json).
ADDRESS_FIELD_LENGTHS = {
    "street": (1, 200),
    "postalCode": (4, 10),
    "city": (1, 100),
    "country": (2, 2),
    "instructions": (0, 200),
}
REQUIRED_ADDRESS_FIELDS = {"street", "city"}
COUNTRIES = {"FR", "BE", "LU"}


def read_create_delivery(body: bytes) -> DeliveryRequest:
    """Lève `UnprocessableMessageError` si le message ne respecte pas le contrat."""
    command = MessageEnvelope.from_body(body)
    if (command.event_type, command.event_version) != ("CreateDelivery", 1):
        raise UnprocessableMessageError("Type ou version de message inconnu")

    payload = command.payload
    if payload.keys() != PAYLOAD_FIELDS:
        raise UnprocessableMessageError("Contenu de CreateDelivery invalide")
    if not is_text(payload["customerId"], 1):
        raise UnprocessableMessageError("Client invalide")
    if not is_text(payload["restaurantName"], 1, RESTAURANT_NAME_MAX_LENGTH):
        raise UnprocessableMessageError("Nom du restaurant invalide")
    if not is_address(payload["pickupAddress"]) or not is_address(payload["deliveryAddress"]):
        raise UnprocessableMessageError("Adresse invalide")

    return DeliveryRequest(
        request_id=command.event_id,
        correlation_id=command.correlation_id,
        order_id=command.order_id,
        customer_id=payload["customerId"],
        restaurant_id=read_restaurant_id(payload["restaurantId"]),
        restaurant_name=payload["restaurantName"],
        pickup_address=payload["pickupAddress"],
        delivery_address=payload["deliveryAddress"],
    )


def read_restaurant_id(value: object) -> UUID:
    try:
        return UUID(value)
    except (ValueError, TypeError, AttributeError) as error:
        raise UnprocessableMessageError("Restaurant invalide") from error


def is_address(value: object) -> bool:
    if not isinstance(value, dict):
        return False
    has_expected_fields = REQUIRED_ADDRESS_FIELDS <= value.keys() <= ADDRESS_FIELD_LENGTHS.keys()
    return (
        has_expected_fields
        and all(is_text(text, *ADDRESS_FIELD_LENGTHS[field]) for field, text in value.items())
        and value.get("country", "FR") in COUNTRIES
    )


def is_text(value: object, min_length: int, max_length: int | None = None) -> bool:
    return isinstance(value, str) and len(value) >= min_length and (max_length is None or len(value) <= max_length)
