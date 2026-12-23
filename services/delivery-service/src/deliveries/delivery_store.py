"""
Missions de livraison dans MongoDB.

Une mission est un seul document, qui contient aussi ses événements à publier et les demandes déjà traitées. MongoDB
modifie un document en une seule opération : le statut et son événement s'enregistrent ensemble, sans transaction.
"""

from datetime import UTC, datetime
from uuid import UUID, uuid4

from pymongo import ASCENDING, ReturnDocument
from pymongo.database import Database
from pymongo.errors import DuplicateKeyError

from deliveries.delivery import (
    AlreadyAcceptedError,
    Delivery,
    DeliveryNotFoundError,
    DeliveryRequest,
    DeliveryStatus,
    InvalidTransitionError,
    NotAssignedCourierError,
    PendingEvent,
)
from deliveries.metrics import DELIVERIES

AVAILABLE_LIST_LIMIT = 50
# Nombre de missions dont les événements sont publiés à chaque passage.
PENDING_EVENTS_BATCH_SIZE = 20
IN_PROGRESS_STATUSES = [DeliveryStatus.ACCEPTED, DeliveryStatus.PICKED_UP, DeliveryStatus.IN_TRANSIT]


class DeliveryStore:
    def __init__(self, database: Database):
        self._deliveries = database["deliveries"]

    def create_indexes(self) -> None:
        """Crée les index manquants. L'index unique garantit une seule mission par commande."""
        self._deliveries.create_index("orderId", unique=True)
        self._deliveries.create_index([("status", ASCENDING), ("createdAt", ASCENDING)])
        self._deliveries.create_index([("courierId", ASCENDING), ("status", ASCENDING)])
        # sparse : l'index ne garde que les missions qui ont un événement à publier.
        self._deliveries.create_index("pendingEvents.eventId", sparse=True)

    def create(self, request: DeliveryRequest) -> bool:
        """
        Crée la mission et prépare `DeliveryCreated`. Rend False si cette demande avait déjà été traitée.

        Une nouvelle demande pour une commande qui a déjà sa mission n'en crée pas une seconde : la réponse est
        seulement préparée une nouvelle fois.
        """
        delivery_id = uuid4()
        try:
            self._deliveries.insert_one(
                {
                    "_id": delivery_id,
                    "orderId": request.order_id,
                    "correlationId": request.correlation_id,
                    "customerId": request.customer_id,
                    "restaurantId": request.restaurant_id,
                    "restaurantName": request.restaurant_name,
                    "pickupAddress": request.pickup_address,
                    "deliveryAddress": request.delivery_address,
                    "status": DeliveryStatus.AVAILABLE,
                    "courierId": None,
                    "createdAt": datetime.now(UTC),
                    "handledRequestIds": [request.request_id],
                    "pendingEvents": [new_event("DeliveryCreated", {"deliveryId": str(delivery_id)})],
                }
            )
        except DuplicateKeyError:
            return self._answer_again(request)
        DELIVERIES.labels(DeliveryStatus.AVAILABLE).inc()
        return True

    def _answer_again(self, request: DeliveryRequest) -> bool:
        existing = self._deliveries.find_one({"orderId": request.order_id}, {"_id": True})
        answer = new_event("DeliveryCreated", {"deliveryId": str(existing["_id"])})
        update = self._deliveries.update_one(
            {"_id": existing["_id"], "handledRequestIds": {"$ne": request.request_id}},
            {"$push": {"handledRequestIds": request.request_id, "pendingEvents": answer}},
        )
        return update.modified_count == 1

    def list_available(self) -> list[Delivery]:
        """Les missions sans livreur, la plus ancienne d'abord."""
        documents = (
            self._deliveries.find({"status": DeliveryStatus.AVAILABLE})
            .sort("createdAt", ASCENDING)
            .limit(AVAILABLE_LIST_LIMIT)
        )
        return [to_delivery(document) for document in documents]

    def list_in_progress(self, courier_id: str) -> list[Delivery]:
        """Les missions acceptées par ce livreur et pas encore livrées, la plus ancienne d'abord."""
        documents = self._deliveries.find(
            {"courierId": courier_id, "status": {"$in": IN_PROGRESS_STATUSES}},
        ).sort("createdAt", ASCENDING)
        return [to_delivery(document) for document in documents]

    def accept(self, delivery_id: UUID, courier_id: str) -> Delivery:
        """Confie la mission au livreur. S'il l'avait déjà acceptée, la rend telle quelle."""
        # Le statut attendu est dans la modification elle-même : si deux livreurs acceptent en même temps, MongoDB
        # n'en laisse passer qu'un. Lire le statut avant de modifier laisserait passer les deux.
        accepted = self._deliveries.find_one_and_update(
            {"_id": delivery_id, "status": DeliveryStatus.AVAILABLE},
            {"$set": {"status": DeliveryStatus.ACCEPTED, "courierId": courier_id}},
            return_document=ReturnDocument.AFTER,
        )
        if accepted is not None:
            DELIVERIES.labels(DeliveryStatus.ACCEPTED).inc()
            return to_delivery(accepted)

        current = self.get(delivery_id)
        if current.courier_id != courier_id:
            raise AlreadyAcceptedError
        return current

    def confirm_pickup(self, delivery_id: UUID, courier_id: str) -> Delivery:
        return self._advance(
            delivery_id,
            courier_id,
            allowed_from=[DeliveryStatus.ACCEPTED],
            new_status=DeliveryStatus.PICKED_UP,
            event_type="DeliveryPickedUp",
        )

    def start_transit(self, delivery_id: UUID, courier_id: str) -> Delivery:
        return self._advance(
            delivery_id,
            courier_id,
            allowed_from=[DeliveryStatus.PICKED_UP],
            new_status=DeliveryStatus.IN_TRANSIT,
        )

    def confirm_delivery(self, delivery_id: UUID, courier_id: str) -> Delivery:
        return self._advance(
            delivery_id,
            courier_id,
            # PICKED_UP aussi : un téléphone sans GPS ne doit pas empêcher de terminer la livraison.
            allowed_from=[DeliveryStatus.PICKED_UP, DeliveryStatus.IN_TRANSIT],
            new_status=DeliveryStatus.DELIVERED,
            event_type="DeliveryCompleted",
        )

    def _advance(
        self,
        delivery_id: UUID,
        courier_id: str,
        allowed_from: list[DeliveryStatus],
        new_status: DeliveryStatus,
        event_type: str | None = None,
    ) -> Delivery:
        """
        Passe la mission à l'étape suivante et prépare son événement. Une étape déjà franchie est rendue telle quelle :
        la même confirmation reçue deux fois ne publie qu'un événement.
        """
        update = {"$set": {"status": new_status}}
        if event_type is not None:
            event = new_event(event_type, {"deliveryId": str(delivery_id), "courierId": courier_id})
            update["$push"] = {"pendingEvents": event}
        advanced = self._deliveries.find_one_and_update(
            {"_id": delivery_id, "courierId": courier_id, "status": {"$in": allowed_from}},
            update,
            return_document=ReturnDocument.AFTER,
        )
        if advanced is not None:
            DELIVERIES.labels(new_status).inc()
            return to_delivery(advanced)

        current = self.get(delivery_id)
        if current.courier_id != courier_id:
            raise NotAssignedCourierError
        if not has_reached(current.status, new_status):
            raise InvalidTransitionError(f"{current.status} ne permet pas de passer à {new_status}")
        return current

    def list_pending_events(self) -> list[PendingEvent]:
        """Les événements à publier. Ceux d'une même mission sont dans l'ordre où ils se sont produits."""
        documents = self._deliveries.find({"pendingEvents.eventId": {"$exists": True}}).limit(PENDING_EVENTS_BATCH_SIZE)
        return [
            PendingEvent(
                delivery_id=document["_id"],
                order_id=document["orderId"],
                correlation_id=document["correlationId"],
                event_id=event["eventId"],
                event_type=event["eventType"],
                occurred_at=event["occurredAt"],
                payload=event["payload"],
            )
            for document in documents
            for event in document["pendingEvents"]
        ]

    def mark_published(self, event: PendingEvent) -> None:
        self._deliveries.update_one(
            {"_id": event.delivery_id}, {"$pull": {"pendingEvents": {"eventId": event.event_id}}}
        )

    def get(self, delivery_id: UUID) -> Delivery:
        return self._find({"_id": delivery_id})

    def get_by_order(self, order_id: UUID) -> Delivery:
        return self._find({"orderId": order_id})

    def _find(self, criteria: dict) -> Delivery:
        document = self._deliveries.find_one(criteria)
        if document is None:
            raise DeliveryNotFoundError
        return to_delivery(document)


def new_event(event_type: str, payload: dict) -> dict:
    return {"eventId": uuid4(), "eventType": event_type, "occurredAt": datetime.now(UTC), "payload": payload}


def has_reached(status: DeliveryStatus, step: DeliveryStatus) -> bool:
    """Les statuts sont déclarés dans l'ordre de la livraison."""
    steps = list(DeliveryStatus)
    return steps.index(status) >= steps.index(step)


def to_delivery(document: dict) -> Delivery:
    return Delivery(
        id=document["_id"],
        order_id=document["orderId"],
        customer_id=document["customerId"],
        restaurant_name=document["restaurantName"],
        pickup_address=document["pickupAddress"],
        delivery_address=document["deliveryAddress"],
        status=DeliveryStatus(document["status"]),
        courier_id=document["courierId"],
    )
