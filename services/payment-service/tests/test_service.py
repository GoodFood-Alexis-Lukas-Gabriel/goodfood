"""La commande `run_service` de bout en bout, les sondes, les métriques et ce que les logs ne doivent pas dire."""

import signal
import socket
from decimal import Decimal
from threading import Event, Timer
from urllib.error import HTTPError
from urllib.request import Request, urlopen
from uuid import uuid4

import pytest
from django.core.management import call_command
from django.db import OperationalError, connection, transaction
from initiate_payment import initiate_payment
from prometheus_client import REGISTRY
from rest_contract import WEBHOOK_CONTRACT, WEBHOOK_PATH

from payments.management.commands.run_service import MAX_REQUEST_BODY_BYTES
from payments.messaging import worker
from payments.messaging.payment_commands import handle_payment_command
from payments.messaging.worker import run_messaging
from payments.mock_provider import MockPaymentProvider
from payments.models import Payment
from payments.providers import PaymentResult


def free_port() -> int:
    with socket.socket() as probe:
        probe.bind(("127.0.0.1", 0))
        return probe.getsockname()[1]


def http_status(port: int, path: str, **request_options) -> int:
    try:
        with urlopen(Request(f"http://127.0.0.1:{port}{path}", **request_options), timeout=5) as response:
            return response.status
    except HTTPError as error:
        return error.code


@pytest.mark.django_db(transaction=True)
def test_the_service_answers_on_its_two_ports_then_stops_on_sigterm(rabbitmq_url, settings):
    settings.RABBITMQ_URL = rabbitmq_url
    settings.HTTP_PORT, settings.METRICS_PORT = free_port(), free_port()
    statuses = {}

    def call_then_stop():
        try:
            for path in ("/health/live", "/health/ready", "/webhooks/stripe", "/metrics"):
                statuses[path] = http_status(settings.HTTP_PORT, path)
            too_large = {"Content-Length": str(MAX_REQUEST_BODY_BYTES)}
            statuses["webhook too large"] = http_status(settings.HTTP_PORT, WEBHOOK_PATH, data=b"", headers=too_large)
            statuses["metrics port"] = http_status(settings.METRICS_PORT, "/metrics")
        finally:
            signal.raise_signal(signal.SIGTERM)

    previous_handlers = {number: signal.getsignal(number) for number in (signal.SIGINT, signal.SIGTERM)}
    timer = Timer(1, call_then_stop)
    timer.start()
    try:
        call_command("run_service")
    finally:
        timer.join()
        for number, handler in previous_handlers.items():
            signal.signal(number, handler)

    assert statuses == {
        "/health/live": 200,
        "/health/ready": 200,
        "/webhooks/stripe": 405,
        # Les métriques ne sortent que par le port de gestion.
        "/metrics": 404,
        # Refusé dès l'annonce de sa taille, avant d'être lu.
        "webhook too large": 413,
        "metrics port": 200,
    }
    assert "413" in WEBHOOK_CONTRACT["responses"]


@pytest.mark.django_db
def test_without_its_database_the_service_is_alive_but_not_ready(client, monkeypatch):
    def fail():
        raise OperationalError("mot-de-passe-dans-l-erreur")

    monkeypatch.setattr(connection, "cursor", fail)

    ready = client.get("/health/ready")

    assert (client.get("/health/live").status_code, ready.status_code) == (200, 503)
    assert b"mot-de-passe" not in ready.content


def metric(name: str, **labels: str) -> float:
    return REGISTRY.get_sample_value(name, labels) or 0


@pytest.mark.django_db(transaction=True)
@pytest.mark.parametrize(
    ("amount", "outcome", "status"),
    [("27.30", "AUTHORIZED", "AUTHORIZED"), ("150", "DECLINED", "DECLINED"), ("250", "ERROR", "UNAVAILABLE")],
)
def test_each_payment_is_counted_once_with_its_duration(amount, outcome, status):
    def counts() -> tuple[float, float]:
        return (
            metric("goodfood_payments_total", provider="mock", status=status),
            metric("goodfood_payment_provider_duration_seconds_count", provider="mock", outcome=outcome),
        )

    payments_before, calls_before = counts()
    command = initiate_payment(amount=float(amount))

    handle_payment_command(command, MockPaymentProvider(), is_last_attempt=True)
    handle_payment_command(command, MockPaymentProvider(), is_last_attempt=True)

    assert counts() == (payments_before + 1, calls_before + 1)


@pytest.mark.django_db(transaction=True)
def test_a_payment_that_is_not_saved_is_not_counted():
    before = metric("goodfood_payments_total", provider="mock", status="AUTHORIZED")

    with pytest.raises(RuntimeError), transaction.atomic():
        Payment.start(uuid4(), Decimal("10"), "mock").record_result(PaymentResult.authorized("ref"))
        raise RuntimeError("annule la transaction")

    assert metric("goodfood_payments_total", provider="mock", status="AUTHORIZED") == before


def test_secrets_never_reach_the_logs(client, settings, monkeypatch, caplog, rabbitmq_url):
    """Mauvais mot de passe du broker, puis webhook mal signé : les deux erreurs se voient, sans aucun secret."""
    settings.RABBITMQ_URL = rabbitmq_url.replace("guest:guest@", "").replace("amqp://", "amqp://app:secret-broker@")
    settings.STRIPE_WEBHOOK_SECRET = "secret-webhook"
    stop_requested = Event()
    monkeypatch.setattr(worker, "RECONNECT_DELAY_SECONDS", 0)
    monkeypatch.setattr(stop_requested, "wait", lambda _: stop_requested.set())

    run_messaging(MockPaymentProvider(), stop_requested)
    client.post(
        "/webhooks/stripe",
        '{"carte": "contenu-recu"}',
        "application/json",
        headers={"Stripe-Signature": "t=1,v1=signature-recue"},
    )

    assert "Broker ou base injoignable" in caplog.text
    assert "Webhook Stripe refusé" in caplog.text
    for secret in ("secret-broker", "secret-webhook", "contenu-recu", "signature-recue"):
        assert secret not in caplog.text
