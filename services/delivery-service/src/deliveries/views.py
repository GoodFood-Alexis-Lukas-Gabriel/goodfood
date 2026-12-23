"""
API du livreur et suivi du client (contrat : apis/openapi/delivery-service.v1.json). L'utilisateur est toujours celui du
jeton.
"""

from uuid import UUID

from django.http import HttpRequest, HttpResponse, JsonResponse
from django.views.decorators.http import require_GET, require_POST

from deliveries.access import ADMIN_ROLE, COURIER_ROLE, CUSTOMER_ROLE, allow_roles
from deliveries.database import delivery_store, position_store
from deliveries.delivery import Delivery
from deliveries.position import Position, read_position
from deliveries.problems import problem
from deliveries.tracking import record_position


@allow_roles(COURIER_ROLE)
@require_GET
def list_available(request: HttpRequest) -> JsonResponse:
    return JsonResponse([to_offer(delivery) for delivery in delivery_store().list_available()], safe=False)


@allow_roles(COURIER_ROLE)
@require_GET
def list_mine(request: HttpRequest) -> JsonResponse:
    deliveries = delivery_store().list_in_progress(request.identity.user_id)
    return JsonResponse([to_json(delivery) for delivery in deliveries], safe=False)


@allow_roles(COURIER_ROLE)
@require_POST
def accept(request: HttpRequest, delivery_id: UUID) -> JsonResponse:
    return JsonResponse(to_json(delivery_store().accept(delivery_id, request.identity.user_id)))


@allow_roles(COURIER_ROLE)
@require_POST
def confirm_pickup(request: HttpRequest, delivery_id: UUID) -> JsonResponse:
    return JsonResponse(to_json(delivery_store().confirm_pickup(delivery_id, request.identity.user_id)))


@allow_roles(COURIER_ROLE)
@require_POST
def confirm_delivery(request: HttpRequest, delivery_id: UUID) -> JsonResponse:
    return JsonResponse(to_json(delivery_store().confirm_delivery(delivery_id, request.identity.user_id)))


@allow_roles(COURIER_ROLE)
@require_POST
def send_position(request: HttpRequest, delivery_id: UUID) -> HttpResponse:
    position = read_position(request.body)
    record_position(delivery_store(), position_store(), delivery_id, request.identity.user_id, position)
    return HttpResponse(status=204)


@allow_roles(CUSTOMER_ROLE, ADMIN_ROLE)
@require_GET
def track_order(request: HttpRequest, order_id: UUID) -> JsonResponse:
    """Statut et dernière position. Un client ne suit que ses commandes ; un administrateur les suit toutes."""
    delivery = delivery_store().get_by_order(order_id)
    is_own_order = delivery.customer_id == request.identity.user_id
    if not is_own_order and ADMIN_ROLE not in request.identity.roles:
        return problem(403, "Cette commande n'est pas la vôtre", "NOT_OWN_ORDER")
    return JsonResponse(to_tracking(delivery, position_store().latest(delivery.id)))


def to_tracking(delivery: Delivery, last_position: Position | None) -> dict:
    return {
        "deliveryId": str(delivery.id),
        "orderId": str(delivery.order_id),
        "status": delivery.status,
        "lastPosition": None
        if last_position is None
        else {
            "longitude": last_position.longitude,
            "latitude": last_position.latitude,
            "recordedAt": last_position.recorded_at.isoformat(),
        },
    }


def to_json(delivery: Delivery) -> dict:
    return {
        "id": str(delivery.id),
        "orderId": str(delivery.order_id),
        "status": delivery.status,
        "restaurantName": delivery.restaurant_name,
        "pickupAddress": delivery.pickup_address,
        "deliveryAddress": delivery.delivery_address,
    }


def to_offer(delivery: Delivery) -> dict:
    """Mission proposée à tous les livreurs : sans les indications du client, qui peuvent contenir un digicode."""
    offer = to_json(delivery)
    offer["deliveryAddress"] = {
        field: value for field, value in delivery.delivery_address.items() if field != "instructions"
    }
    return offer
