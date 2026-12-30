"""
API du livreur et suivi du client (contrat : apis/openapi/delivery-service.v1.json). L'utilisateur est toujours celui du
jeton.
"""

from functools import partial
from uuid import UUID

from django.http import HttpRequest, HttpResponse, JsonResponse, StreamingHttpResponse
from django.views.decorators.http import require_GET, require_POST

from deliveries.access import ADMIN_ROLE, COURIER_ROLE, CUSTOMER_ROLE, allow_roles
from deliveries.database import delivery_store, position_store
from deliveries.delivery import Delivery, NotAssignedCourierError, NotOwnOrderError
from deliveries.demo_route import ATTRIBUTION, ROUTE
from deliveries.position import Position, read_position
from deliveries.tokens import Identity
from deliveries.tracking import record_position
from deliveries.tracking_stream import stream_tracking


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
    """Statut et dernière position. Sert de repli quand le flux est coupé."""
    check_can_track(request.identity, order_id)
    return JsonResponse(read_tracking(order_id))


@allow_roles(CUSTOMER_ROLE, ADMIN_ROLE)
@require_GET
def stream_order(request: HttpRequest, order_id: UUID) -> StreamingHttpResponse:
    """Le même suivi, envoyé à chaque changement. Demande un serveur ASGI."""
    check_can_track(request.identity, order_id)
    events = stream_tracking(partial(read_tracking, order_id), request.identity.token_expires_at)
    return StreamingHttpResponse(events, content_type="text/event-stream", headers={"Cache-Control": "no-cache"})


@allow_roles(COURIER_ROLE, CUSTOMER_ROLE, ADMIN_ROLE)
@require_GET
def show_route(request: HttpRequest, delivery_id: UUID) -> JsonResponse:
    """Le trajet à afficher. Le même pour toutes les livraisons : trajet de démonstration (décision D-05)."""
    check_can_see_route(request.identity, delivery_store().get(delivery_id))
    path = [{"longitude": longitude, "latitude": latitude} for longitude, latitude in ROUTE]
    return JsonResponse({"start": path[0], "destination": path[-1], "path": path, "attribution": ATTRIBUTION})


def check_can_see_route(identity: Identity, delivery: Delivery) -> None:
    is_assigned_courier = COURIER_ROLE in identity.roles and delivery.courier_id == identity.user_id
    is_own_order = CUSTOMER_ROLE in identity.roles and delivery.customer_id == identity.user_id
    if is_assigned_courier or is_own_order or ADMIN_ROLE in identity.roles:
        return
    raise NotAssignedCourierError if COURIER_ROLE in identity.roles else NotOwnOrderError


def check_can_track(identity: Identity, order_id: UUID) -> None:
    """Un client ne suit que ses commandes ; un administrateur les suit toutes."""
    is_own_order = delivery_store().get_by_order(order_id).customer_id == identity.user_id
    if not is_own_order and ADMIN_ROLE not in identity.roles:
        raise NotOwnOrderError


def read_tracking(order_id: UUID) -> dict:
    delivery = delivery_store().get_by_order(order_id)
    return to_tracking(delivery, position_store().latest(delivery.id))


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
