"""Flux temps réel, à travers un vrai serveur ASGI et de vraies connexions HTTP."""

import json
import time
from collections.abc import Iterator
from contextlib import contextmanager
from datetime import UTC, datetime, timedelta
from http.client import HTTPResponse
from threading import Thread
from urllib.error import HTTPError
from urllib.request import Request, urlopen

import pytest
import uvicorn
from delivery_requests import create_delivery
from django.core.asgi import get_asgi_application
from prometheus_client import REGISTRY
from pymongo.errors import AutoReconnect

from deliveries import tracking_stream
from deliveries.position import Position
from deliveries.position_store import PositionStore
from deliveries.tracking import record_position

COURIER = "courier-1"
CUSTOMER = "customer-1"  # celui de delivery_requests.py
READ_INTERVAL_SECONDS = 0.05
TIMEOUT_SECONDS = 10


@pytest.fixture
def server_url(api, monkeypatch):
    """Le service lancé par uvicorn. `api` a déjà branché la base du test et le faux Keycloak."""
    monkeypatch.setattr(tracking_stream, "READ_INTERVAL_SECONDS", READ_INTERVAL_SECONDS)
    config = uvicorn.Config(
        get_asgi_application(), port=0, lifespan="off", log_config=None, timeout_graceful_shutdown=1
    )
    server = uvicorn.Server(config)
    thread = Thread(target=server.run, daemon=True)
    thread.start()
    wait_until(lambda: server.started)
    yield f"http://127.0.0.1:{server.servers[0].sockets[0].getsockname()[1]}"
    server.should_exit = True
    thread.join(TIMEOUT_SECONDS)


@pytest.fixture
def open_stream(server_url, keycloak):
    @contextmanager
    def connect(delivery, user_id: str = CUSTOMER, **claims) -> Iterator[HTTPResponse]:
        token = keycloak.token(user_id, "CUSTOMER", **claims)
        url = f"{server_url}/deliveries/by-order/{delivery.order_id}/stream"
        with urlopen(Request(url, headers={"Authorization": f"Bearer {token}"}), timeout=TIMEOUT_SECONDS) as stream:
            yield stream

    return connect


@pytest.fixture
def positions(database):
    return PositionStore(database)


@pytest.fixture
def accepted(store):
    return store.accept(create_delivery(store).id, COURIER)


def wait_until(condition) -> None:
    deadline = time.monotonic() + TIMEOUT_SECONDS
    while not condition():
        if time.monotonic() > deadline:
            pytest.fail("La condition attendue n'est jamais arrivée")
        time.sleep(0.02)


def next_tracking(stream: HTTPResponse) -> dict | None:
    """Le suivi porté par le prochain événement, ou None si le serveur a fermé le flux."""
    for line in stream:
        if line.startswith(b"data: "):
            return json.loads(line.removeprefix(b"data: "))
    return None


def position(longitude: float, seconds_ago: int = 1) -> Position:
    return Position(longitude, 50.63, datetime.now(UTC) - timedelta(seconds=seconds_ago))


def test_the_customer_follows_the_courier_until_the_delivery(open_stream, store, positions, accepted):
    with open_stream(accepted) as stream:
        assert stream.headers["Content-Type"] == "text/event-stream"
        connected = next_tracking(stream)
        record_position(store, positions, accepted.id, COURIER, position(3.06))
        moved = next_tracking(stream)
        store.confirm_pickup(accepted.id, COURIER)
        picked_up = next_tracking(stream)
        store.confirm_delivery(accepted.id, COURIER)
        delivered = next_tracking(stream)
        end = next_tracking(stream)

    assert (connected["status"], connected["lastPosition"]) == ("ACCEPTED", None)
    assert moved["lastPosition"]["longitude"] == 3.06
    assert [picked_up["status"], delivered["status"]] == ["PICKED_UP", "DELIVERED"]
    assert end is None


def test_a_customer_who_reconnects_gets_the_current_state_first(
    open_stream, api, keycloak, store, positions, accepted
):
    with open_stream(accepted) as stream:
        next_tracking(stream)
    # Deux relevés de la même milliseconde seraient pris pour un seul, renvoyé après une coupure.
    record_position(store, positions, accepted.id, COURIER, position(3.06, seconds_ago=2))
    record_position(store, positions, accepted.id, COURIER, position(3.07, seconds_ago=1))

    with open_stream(accepted) as stream:
        after_reconnection = next_tracking(stream)

    assert after_reconnection["lastPosition"]["longitude"] == 3.07
    # Le repli par polling donne la même chose.
    headers = {"Authorization": f"Bearer {keycloak.token(CUSTOMER, 'CUSTOMER')}"}
    assert api.get(f"/deliveries/by-order/{accepted.order_id}", headers=headers).json() == after_reconnection


def test_another_customer_receives_nothing(open_stream, accepted):
    """AUTH-5 de la stratégie de tests."""
    with pytest.raises(HTTPError) as refusal, open_stream(accepted, user_id="customer-2"):
        pass

    assert refusal.value.code == 403
    assert json.loads(refusal.value.read())["code"] == "NOT_OWN_ORDER"


def test_the_stream_closes_when_the_token_expires(open_stream, accepted):
    """AUTH-5 de la stratégie de tests."""
    expires_at = int(time.time()) + 2

    with open_stream(accepted, exp=expires_at) as stream:
        connected = next_tracking(stream)
        end = next_tracking(stream)
    closed_at = time.time()

    assert connected["status"] == "ACCEPTED"
    assert end is None
    assert expires_at <= closed_at < expires_at + 1


def test_a_quiet_stream_sends_a_sign_of_life(open_stream, accepted, monkeypatch):
    monkeypatch.setattr(tracking_stream, "KEEP_ALIVE_SECONDS", 0.1)

    with open_stream(accepted) as stream:
        next_tracking(stream)
        assert stream.readline() == b"\n"
        assert stream.readline() == b": keep-alive\n"


def test_the_stream_closes_when_the_database_stops_answering(open_stream, accepted, monkeypatch):
    def fail(*_):
        raise AutoReconnect("panne simulée")

    with open_stream(accepted) as stream:
        next_tracking(stream)
        monkeypatch.setattr(PositionStore, "latest", fail)

        assert next_tracking(stream) is None


def test_nothing_is_read_any_more_once_the_customer_has_left(open_stream, accepted, monkeypatch):
    latest, reads = PositionStore.latest, []

    def count_reads(self, delivery_id):
        reads.append(delivery_id)
        return latest(self, delivery_id)

    monkeypatch.setattr(PositionStore, "latest", count_reads)
    with open_stream(accepted) as stream:
        next_tracking(stream)

    def reads_have_stopped() -> bool:
        count = len(reads)
        time.sleep(10 * READ_INTERVAL_SECONDS)
        return len(reads) == count

    wait_until(reads_have_stopped)
    assert reads


def test_many_open_streams_do_not_block_the_service(open_stream, store, positions, accepted):
    streams = [open_stream(accepted) for _ in range(50)]
    connections = [stream.__enter__() for stream in streams]
    try:
        for connection in connections:
            assert next_tracking(connection)["lastPosition"] is None

        record_position(store, positions, accepted.id, COURIER, position(3.06))

        for connection in connections:
            assert next_tracking(connection)["lastPosition"]["longitude"] == 3.06
    finally:
        for stream in streams:
            stream.__exit__(None, None, None)


def test_open_streams_are_counted(open_stream, accepted):
    def open_count() -> float:
        return REGISTRY.get_sample_value("goodfood_tracking_streams")

    before = open_count()
    with open_stream(accepted) as stream:
        next_tracking(stream)
        assert open_count() == before + 1

    wait_until(lambda: open_count() == before)
