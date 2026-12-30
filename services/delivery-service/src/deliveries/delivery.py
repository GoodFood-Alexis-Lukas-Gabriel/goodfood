"""Mission de livraison : ses statuts, ses données et les refus possibles."""

from dataclasses import dataclass
from datetime import datetime
from enum import StrEnum
from uuid import UUID


class DeliveryStatus(StrEnum):
    AVAILABLE = "AVAILABLE"
    ACCEPTED = "ACCEPTED"
    PICKED_UP = "PICKED_UP"
    IN_TRANSIT = "IN_TRANSIT"
    DELIVERED = "DELIVERED"


@dataclass(frozen=True)
class DeliveryRequest:
    """Demande de livraison envoyée par la Saga (`CreateDelivery`)."""

    # L'`eventId` du message : reconnaît une demande reçue deux fois.
    request_id: UUID
    correlation_id: str
    order_id: UUID
    customer_id: str
    restaurant_id: UUID
    restaurant_name: str
    pickup_address: dict
    delivery_address: dict


@dataclass(frozen=True)
class Delivery:
    id: UUID
    order_id: UUID
    customer_id: str
    restaurant_name: str
    pickup_address: dict
    delivery_address: dict
    status: DeliveryStatus
    # None tant qu'aucun livreur n'a accepté la mission.
    courier_id: str | None


@dataclass(frozen=True)
class PendingEvent:
    """Événement enregistré avec sa mission, pas encore publié sur RabbitMQ."""

    delivery_id: UUID
    order_id: UUID
    correlation_id: str
    event_id: UUID
    event_type: str
    occurred_at: datetime
    payload: dict


class DeliveryNotFoundError(Exception):
    """Aucune mission ne porte cet identifiant."""


class AlreadyAcceptedError(Exception):
    """Un autre livreur a déjà pris la mission."""


class NotAssignedCourierError(Exception):
    """Ce livreur n'est pas celui qui a accepté la mission."""


class NotOwnOrderError(Exception):
    """Cette commande est celle d'un autre client."""


class InvalidTransitionError(Exception):
    """La mission n'en est pas à l'étape qui permet cette action."""
