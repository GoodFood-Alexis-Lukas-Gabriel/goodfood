"""Suivi d'une livraison : le livreur envoie ses positions, le client voit la dernière."""

from uuid import UUID

from deliveries.delivery import DeliveryStatus, InvalidTransitionError, NotAssignedCourierError
from deliveries.delivery_store import DeliveryStore
from deliveries.position import Position
from deliveries.position_store import PositionStore


def record_position(
    deliveries: DeliveryStore, positions: PositionStore, delivery_id: UUID, courier_id: str, position: Position
) -> None:
    """Enregistre la position. La première après la récupération du repas passe la mission en `IN_TRANSIT`."""
    delivery = deliveries.get(delivery_id)
    if delivery.courier_id != courier_id:
        raise NotAssignedCourierError
    if delivery.status is DeliveryStatus.DELIVERED:
        raise InvalidTransitionError("La livraison est terminée : le livreur n'est plus suivi")

    positions.add(delivery_id, courier_id, position)
    if delivery.status is DeliveryStatus.PICKED_UP:
        deliveries.start_transit(delivery_id, courier_id)
