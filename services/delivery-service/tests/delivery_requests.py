from uuid import uuid4

from deliveries.delivery import Delivery, DeliveryRequest
from deliveries.delivery_store import DeliveryStore


def new_request() -> DeliveryRequest:
    return DeliveryRequest(
        request_id=uuid4(),
        correlation_id="correlation-1",
        order_id=uuid4(),
        customer_id="customer-1",
        restaurant_id=uuid4(),
        restaurant_name="GoodFood Lille",
        pickup_address={"street": "12 rue Faidherbe", "city": "Lille"},
        delivery_address={
            "street": "3 rue Nationale",
            "postalCode": "59000",
            "city": "Lille",
            "country": "FR",
            "instructions": "Digicode 1234",
        },
    )


def create_delivery(store: DeliveryStore) -> Delivery:
    request = new_request()
    store.create(request)
    return next(delivery for delivery in store.list_available() if delivery.order_id == request.order_id)
