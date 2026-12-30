"""La commande `run_service` de bout en bout, les sondes, les métriques et ce que les logs ne doivent pas dire."""

import signal
import socket
import time
from threading import Event, Thread
from urllib.error import HTTPError
from urllib.request import Request, urlopen

import pytest
from delivery_requests import create_delivery, new_request
from django.core.management import call_command
from django.test import override_settings
from prometheus_client import REGISTRY
from pymongo.errors import OperationFailure

from deliveries import health
from deliveries.messaging import worker
from deliveries.messaging.worker import run_messaging

COURIER = "courier-1"
CUSTOMER = "customer-1"  # celui de delivery_requests.py
TIMEOUT_SECONDS = 15


def free_port() -> int:
    with socket.socket() as probe:
        probe.bind(("127.0.0.1", 0))
        return probe.getsockname()[1]


def http_status(port: int, path: str) -> int:
    try:
        with urlopen(f"http://127.0.0.1:{port}{path}", timeout=5) as response:
            return response.status
    except HTTPError as error:
        return error.code


def wait_until_open(port: int) -> None:
    deadline = time.monotonic() + TIMEOUT_SECONDS
    while True:
        try:
            socket.create_connection(("127.0.0.1", port), timeout=1).close()
            return
        except OSError:
            if time.monotonic() > deadline:
                raise
            time.sleep(0.05)


@pytest.fixture
def signal_handlers():
    """Remet après le test les réactions aux signaux que `run_service` a changées."""
    previous_handlers = {number: signal.getsignal(number) for number in (signal.SIGINT, signal.SIGTERM)}
    yield
    for number, handler in previous_handlers.items():
        signal.signal(number, handler)


def test_the_service_answers_on_its_two_ports_then_stops_even_with_an_open_stream(
    api, store, keycloak, rabbitmq_url, signal_handlers
):
    http_port, metrics_port = free_port(), free_port()
    order_id = create_delivery(store).order_id
    stream_request = Request(
        f"http://127.0.0.1:{http_port}/deliveries/by-order/{order_id}/stream",
        headers={"Authorization": f"Bearer {keycloak.token(CUSTOMER, 'CUSTOMER')}"},
    )
    statuses, stream_start, stopped_at = {}, [], []

    def call_then_stop():
        try:
            wait_until_open(http_port)
            for path in ("/health/live", "/health/ready", "/deliveries/available", "/metrics"):
                statuses[path] = http_status(http_port, path)
            statuses["metrics port"] = http_status(metrics_port, "/metrics")
            stream = urlopen(stream_request, timeout=TIMEOUT_SECONDS)
            stream_start.append(stream.readline())
        finally:
            stopped_at.append(time.monotonic())
            signal.raise_signal(signal.SIGTERM)

    caller = Thread(target=call_then_stop)
    caller.start()
    with override_settings(RABBITMQ_URL=rabbitmq_url, HTTP_PORT=http_port, METRICS_PORT=metrics_port):
        call_command("run_service")
    caller.join()

    assert statuses == {
        "/health/live": 200,
        "/health/ready": 200,
        "/deliveries/available": 401,
        # Les métriques ne sortent que par le port de gestion.
        "/metrics": 404,
        "metrics port": 200,
    }
    assert stream_start == [b"event: tracking\n"]
    # Kubernetes laisse 30 s (terminationGracePeriodSeconds du chart).
    assert time.monotonic() - stopped_at[0] < 10


def test_without_its_database_the_service_is_alive_but_not_ready(api, monkeypatch):
    def fail():
        raise OperationFailure("mot-de-passe-dans-l-erreur")

    monkeypatch.setattr(health, "mission_database", fail)

    ready = api.get("/health/ready")

    assert (api.get("/health/live").status_code, ready.status_code) == (200, 503)
    assert b"mot-de-passe" not in ready.content


def deliveries_counted(status: str) -> float:
    return REGISTRY.get_sample_value("goodfood_deliveries_total", {"status": status}) or 0


def test_each_step_of_a_delivery_is_counted_once(store):
    statuses = ["AVAILABLE", "ACCEPTED", "PICKED_UP", "DELIVERED"]
    before = [deliveries_counted(status) for status in statuses]
    request = new_request()

    for _ in range(2):
        store.create(request)
    delivery_id = store.get_by_order(request.order_id).id
    for action in (store.accept, store.confirm_pickup, store.confirm_delivery):
        # Une action répétée ne compte pas deux fois.
        action(delivery_id, COURIER)
        action(delivery_id, COURIER)

    assert [deliveries_counted(status) for status in statuses] == [count + 1 for count in before]


def test_the_broker_password_never_reaches_the_logs(rabbitmq_url, monkeypatch, caplog):
    wrong_url = rabbitmq_url.replace("guest:guest@", "app:secret-broker@")
    assert "secret-broker" in wrong_url
    stop_requested = Event()
    monkeypatch.setattr(worker, "RECONNECT_DELAY_SECONDS", 0)
    monkeypatch.setattr(stop_requested, "wait", lambda _: stop_requested.set())

    with override_settings(RABBITMQ_URL=wrong_url):
        run_messaging(stop_requested)

    assert "Broker ou base injoignable" in caplog.text
    assert "secret-broker" not in caplog.text
