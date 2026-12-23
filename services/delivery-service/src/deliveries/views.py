"""API du livreur (contrat : apis/openapi/delivery-service.v1.json). Le livreur est toujours celui du jeton."""

from uuid import UUID

from django.http import HttpRequest, JsonResponse
from django.views.decorators.http import require_GET, require_POST

from deliveries.access import COURIER_ROLE, allow_roles
from deliveries.database import delivery_store
from deliveries.delivery import Delivery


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
