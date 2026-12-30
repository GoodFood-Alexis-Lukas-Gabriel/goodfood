import json
from datetime import UTC, datetime, timedelta
from pathlib import Path
from uuid import uuid4

import pytest
from delivery_requests import create_delivery
from jsonschema import Draft202012Validator, FormatChecker

from deliveries.position import Position
from deliveries.position_store import PositionStore

COURIER = "courier-1"
CUSTOMER = "customer-1"  # celui de delivery_requests.py
CONTRACT = json.loads(
    (Path(__file__).parents[3] / "apis/openapi/delivery-service.v1.json").read_text(encoding="utf-8")
)
STARTED_AT = datetime.now(UTC).replace(microsecond=0) - timedelta(minutes=10)


@pytest.fixture
def as_user(keycloak):
    def headers(user_id: str, role: str) -> dict[str, str]:
        return {"Authorization": f"Bearer {keycloak.token(user_id, role)}"}

    return headers


@pytest.fixture
def send(api, as_user):
    def send_position(delivery, courier_id: str = COURIER, **changes):
        return api.post(
            f"/deliveries/{delivery.id}/positions",
            data={**position_at(0), **changes},
            content_type="application/json",
            headers=as_user(courier_id, "COURIER"),
        )

    return send_position


@pytest.fixture
def track(api, as_user):
    def track_order(order_id, user_id: str = CUSTOMER, role: str = "CUSTOMER"):
        return api.get(f"/deliveries/by-order/{order_id}", headers=as_user(user_id, role))

    return track_order


@pytest.fixture
def accepted(store):
    return store.accept(create_delivery(store).id, COURIER)


def position_at(seconds: int, longitude: float = 3.06, latitude: float = 50.63) -> dict:
    recorded_at = STARTED_AT + timedelta(seconds=seconds)
    return {"longitude": longitude, "latitude": latitude, "recordedAt": recorded_at.isoformat()}


def test_successive_positions_are_kept_as_geojson_history(send, accepted, database):
    send(accepted, **position_at(0, longitude=3.06))
    send(accepted, **position_at(5, longitude=3.07))

    first, second = database["positions"].find().sort("recordedAt")
    assert first["location"] == {"type": "Point", "coordinates": [3.06, 50.63]}
    assert second["location"] == {"type": "Point", "coordinates": [3.07, 50.63]}
    assert first["recordedAt"] == STARTED_AT
    assert (first["deliveryId"], first["courierId"]) == (accepted.id, COURIER)


def test_positions_can_be_searched_by_distance(send, accepted, database):
    """L'index 2dsphere existe : sans lui, MongoDB refuse $near."""
    send(accepted, **position_at(0, longitude=3.06))
    send(accepted, **position_at(5, longitude=4.0))
    near_lille = {"$geometry": {"type": "Point", "coordinates": [3.06, 50.63]}, "$maxDistance": 1000}

    [found] = database["positions"].find({"location": {"$near": near_lille}})

    assert found["location"]["coordinates"] == [3.06, 50.63]


def test_the_customer_sees_the_status_and_the_last_position(send, track, accepted):
    before = track(accepted.order_id).json()
    send(accepted, **position_at(0))
    after = track(accepted.order_id).json()

    assert (before["status"], before["lastPosition"]) == ("ACCEPTED", None)
    assert after["lastPosition"] == position_at(0)
    for tracking in (before, after):
        schema = {"$ref": "#/components/schemas/Tracking", "components": CONTRACT["components"]}
        Draft202012Validator(schema, format_checker=FormatChecker()).validate(tracking)


def test_a_delayed_position_does_not_move_the_courier_back(send, track, accepted, database):
    """APP-15 de la stratégie de tests."""
    send(accepted, **position_at(10, longitude=3.07))
    delayed = send(accepted, **position_at(5, longitude=3.06))

    assert delayed.status_code == 204
    assert track(accepted.order_id).json()["lastPosition"] == position_at(10, longitude=3.07)
    assert database["positions"].count_documents({}) == 2


def test_a_position_sent_twice_is_kept_once(send, accepted, database):
    assert [send(accepted).status_code for _ in range(2)] == [204, 204]

    assert database["positions"].count_documents({}) == 1


def test_the_first_position_after_pickup_starts_the_transit(send, store, accepted):
    send(accepted, **position_at(0))
    status_before_pickup = store.get(accepted.id).status
    store.confirm_pickup(accepted.id, COURIER)

    send(accepted, **position_at(5))
    send(accepted, **position_at(10))

    assert status_before_pickup == "ACCEPTED"
    assert store.get(accepted.id).status == "IN_TRANSIT"


def test_the_courier_is_no_longer_tracked_after_the_delivery(send, store, accepted, database):
    store.confirm_pickup(accepted.id, COURIER)
    store.confirm_delivery(accepted.id, COURIER)

    refusal = send(accepted)

    assert (refusal.status_code, refusal.json()["code"]) == (409, "INVALID_TRANSITION")
    assert database["positions"].count_documents({}) == 0


def test_only_the_courier_of_the_delivery_can_send_a_position(send, store, accepted, database):
    """AUTH-2 de la stratégie de tests."""
    nobody_s_delivery = create_delivery(store)

    refusals = [send(accepted, courier_id="courier-2"), send(nobody_s_delivery)]

    assert [(refusal.status_code, refusal.json()["code"]) for refusal in refusals] == [
        (403, "NOT_ASSIGNED_COURIER")
    ] * 2
    assert database["positions"].count_documents({}) == 0


def test_a_customer_cannot_track_the_order_of_another(send, track, accepted):
    """AUTH-2 de la stratégie de tests."""
    send(accepted)

    refusal = track(accepted.order_id, user_id="customer-2")

    assert (refusal.status_code, refusal.json()["code"]) == (403, "NOT_OWN_ORDER")
    assert "longitude" not in refusal.content.decode()


def test_an_administrator_can_track_any_order(track, accepted):
    assert track(accepted.order_id, user_id="admin-1", role="ADMIN").status_code == 200


def test_an_order_without_delivery_is_reported(track):
    refusal = track(uuid4())

    assert (refusal.status_code, refusal.json()["code"]) == (404, "DELIVERY_NOT_FOUND")


@pytest.mark.parametrize(
    "changes",
    [
        pytest.param({"longitude": 180.1}, id="longitude hors du globe"),
        pytest.param({"latitude": -90.1}, id="latitude hors du globe"),
        pytest.param({"latitude": float("nan")}, id="NaN"),
        pytest.param({"latitude": "50.63"}, id="latitude en texte"),
        pytest.param({"longitude": True}, id="longitude booléenne"),
        pytest.param({"recordedAt": "hier"}, id="date illisible"),
        pytest.param({"recordedAt": None}, id="date absente"),
        pytest.param({"recordedAt": "2026-12-23T12:00:00"}, id="date sans fuseau"),
        pytest.param({"recordedAt": "2999-01-01T00:00:00Z"}, id="date dans le futur"),
    ],
)
def test_an_invalid_position_is_refused(send, accepted, database, changes):
    refusal = send(accepted, **changes)

    assert (refusal.status_code, refusal.json()["code"]) == (400, "INVALID_POSITION")
    assert database["positions"].count_documents({}) == 0


@pytest.mark.parametrize("body", [b"{", b"\xff", b"[]", b"12"])
def test_an_unreadable_body_is_refused(api, as_user, accepted, body):
    path = f"/deliveries/{accepted.id}/positions"

    refusal = api.post(path, data=body, content_type="application/json", headers=as_user(COURIER, "COURIER"))

    assert (refusal.status_code, refusal.json()["code"]) == (400, "INVALID_POSITION")


def test_looking_for_the_last_position_reads_a_single_document(database):
    positions = PositionStore(database)
    positions.create_indexes()
    delivery_id = uuid4()
    for seconds in range(20):
        positions.add(delivery_id, COURIER, Position(3.06, 50.63, STARTED_AT + timedelta(seconds=seconds)))

    search = database["positions"].find({"deliveryId": delivery_id}).sort("recordedAt", -1).limit(1).explain()

    assert positions.latest(delivery_id).recorded_at == STARTED_AT + timedelta(seconds=19)
    assert search["executionStats"]["totalDocsExamined"] == 1
