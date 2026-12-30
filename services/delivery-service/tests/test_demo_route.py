import json
import time
from itertools import pairwise
from pathlib import Path
from types import SimpleNamespace
from uuid import uuid4

import pytest
from delivery_requests import create_delivery
from django.core.management import CommandError, call_command
from jsonschema import Draft202012Validator

from deliveries.demo_route import ROUTE, distance, point_along_route
from deliveries.management.commands import simulate_courier

COURIER = "courier-1"
CUSTOMER = "customer-1"  # celui de delivery_requests.py
CONTRACT = json.loads(
    (Path(__file__).parents[3] / "apis/openapi/delivery-service.v1.json").read_text(encoding="utf-8")
)


@pytest.fixture
def get_route(api, keycloak):
    def get(delivery_id, user_id: str, role: str):
        headers = {"Authorization": f"Bearer {keycloak.token(user_id, role)}"}
        return api.get(f"/deliveries/{delivery_id}/route", headers=headers)

    return get


@pytest.fixture
def accepted(store):
    return store.accept(create_delivery(store).id, COURIER)


def simulate(order_id) -> None:
    call_command("simulate_courier", str(order_id), duration=0.5, interval=0.05)


def recorded_points(database) -> list[tuple[float, float]]:
    return [tuple(document["location"]["coordinates"]) for document in database["positions"].find().sort("recordedAt")]


def test_the_courier_goes_from_the_start_to_the_destination_at_a_steady_pace():
    points = [point_along_route(step / 1000) for step in range(1001)]

    steps = [distance(start, end) for start, end in pairwise(points)]
    assert points[0] == ROUTE[0]
    assert points[-1] == pytest.approx(ROUTE[-1])
    # Un pas qui passe un virage est un peu plus court en ligne droite, jamais plus long.
    assert max(steps) == pytest.approx(sum(distance(*segment) for segment in pairwise(ROUTE)) / 1000, rel=0.01)


@pytest.mark.parametrize(("user_id", "role"), [(COURIER, "COURIER"), (CUSTOMER, "CUSTOMER"), ("admin-1", "ADMIN")])
def test_the_route_can_be_displayed(get_route, accepted, user_id, role):
    route = get_route(accepted.id, user_id, role).json()

    schema = {"$ref": "#/components/schemas/Route", "components": CONTRACT["components"]}
    Draft202012Validator(schema).validate(route)
    assert [(point["longitude"], point["latitude"]) for point in route["path"]] == ROUTE
    assert (route["start"], route["destination"]) == (route["path"][0], route["path"][-1])


@pytest.mark.parametrize(("user_id", "role"), [("courier-2", "COURIER"), ("customer-2", "CUSTOMER")])
def test_the_route_of_someone_else_is_refused(get_route, accepted, user_id, role):
    """AUTH-2 de la stratégie de tests."""
    assert get_route(accepted.id, user_id, role).status_code == 403


def test_the_simulated_courier_reaches_the_destination(service_on_test_database, store, database, accepted):
    store.confirm_pickup(accepted.id, COURIER)

    simulate(accepted.order_id)

    points = recorded_points(database)
    assert (points[0], points[-1]) == (ROUTE[0], ROUTE[-1])
    assert len(set(points)) > 2
    assert store.get(accepted.id).status == "IN_TRANSIT"


def test_the_simulation_stops_when_the_delivery_is_confirmed(
    service_on_test_database, store, database, accepted, monkeypatch
):
    store.confirm_pickup(accepted.id, COURIER)
    # Le livreur confirme pendant la première pause. Seule l'horloge de la commande est remplacée : les autres threads
    # du test appellent aussi time.sleep.
    clock = SimpleNamespace(monotonic=time.monotonic, sleep=lambda _: store.confirm_delivery(accepted.id, COURIER))
    monkeypatch.setattr(simulate_courier, "time", clock)

    simulate(accepted.order_id)

    assert recorded_points(database) == [ROUTE[0]]


def test_the_simulation_needs_a_courier_on_the_way(service_on_test_database, database, accepted):
    with pytest.raises(CommandError, match="ACCEPTED"):
        simulate(accepted.order_id)
    with pytest.raises(CommandError, match="pas de mission"):
        simulate(uuid4())

    assert recorded_points(database) == []
