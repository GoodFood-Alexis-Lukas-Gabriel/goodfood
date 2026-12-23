import json
from uuid import UUID, uuid4


def initiate_payment(order_id: UUID | None = None) -> bytes:
    command = {
        "eventId": str(uuid4()),
        "eventType": "InitiatePayment",
        "eventVersion": 1,
        "correlationId": "test",
        "orderId": str(order_id or uuid4()),
        "occurredAt": "2026-12-23T12:00:00Z",
        "payload": {"amount": 27.3, "currency": "EUR"},
    }
    return json.dumps(command).encode()
