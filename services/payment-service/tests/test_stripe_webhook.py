"""Webhooks fabriqués par le test, sans Internet (docs/test-strategy.md, APP-17)."""

import json
import time
from decimal import Decimal
from uuid import uuid4

import pytest
import stripe
from fake_stripe import DECLINED_CARD, provider_for
from initiate_payment import initiate_payment

from payments.messaging.payment_commands import handle_payment_command
from payments.models import OutboxMessage, Payment, PaymentStatus
from payments.providers import PaymentResult

pytestmark = pytest.mark.django_db

SECRET = "secret-de-test"
AUTHORIZED_EVENT = "payment_intent.succeeded"
FAILED_EVENT = "payment_intent.payment_failed"


@pytest.fixture(autouse=True)
def stripe_settings(settings, monkeypatch, provider):
    settings.STRIPE_WEBHOOK_SECRET = SECRET
    monkeypatch.setattr("payments.stripe_webhook.configured_stripe_provider", lambda: provider)


@pytest.fixture
def pending_payment(provider) -> Payment:
    """Accepté par Stripe, mais le service s'est arrêté avant de l'enregistrer."""
    payment = Payment.start(uuid4(), Decimal("27.30"), provider.name)
    provider.authorize(payment.to_request())
    return payment


def event_body(event_type: str, metadata: dict) -> str:
    payment_intent = {"id": "pi_1", "object": "payment_intent", "metadata": metadata}
    return json.dumps({"id": "evt_1", "object": "event", "type": event_type, "data": {"object": payment_intent}})


def signature_of(body: str, secret: str = SECRET, timestamp: int | None = None) -> str:
    return stripe.WebhookSignature.generate_signature_header(body, secret, timestamp)


def send(client, body: str, signature: str | None) -> int:
    headers = {} if signature is None else {"Stripe-Signature": signature}
    response = client.post("/webhooks/stripe", body, content_type="application/json", headers=headers)
    return response.status_code


def send_event(client, event_type: str, order_id: object) -> int:
    body = event_body(event_type, {"order_id": str(order_id)})
    return send(client, body, signature_of(body))


def status_of(payment: Payment) -> str:
    return Payment.objects.get(pk=payment.pk).status


def test_an_authorization_settles_the_pending_payment(client, pending_payment):
    assert send_event(client, AUTHORIZED_EVENT, pending_payment.order_id) == 204

    pending_payment.refresh_from_db()
    assert (pending_payment.status, pending_payment.provider_reference) == (PaymentStatus.AUTHORIZED, "pi_1")


def test_a_refusal_settles_the_pending_payment(client, fake_stripe):
    payment = Payment.start(uuid4(), Decimal("27.30"), "stripe")
    provider_for(fake_stripe, DECLINED_CARD).authorize(payment.to_request())

    assert send_event(client, FAILED_EVENT, payment.order_id) == 204

    payment.refresh_from_db()
    assert (payment.status, payment.failure_reason) == (PaymentStatus.DECLINED, "INSUFFICIENT_FUNDS")


def test_the_saga_receives_one_answer(client, pending_payment, provider):
    send_event(client, AUTHORIZED_EVENT, pending_payment.order_id)
    send_event(client, AUTHORIZED_EVENT, pending_payment.order_id)
    assert not OutboxMessage.objects.exists()

    handle_payment_command(initiate_payment(pending_payment.order_id), provider, is_last_attempt=True)

    assert OutboxMessage.objects.get().body["eventType"] == "PaymentAuthorized"


def test_the_same_webhook_twice_changes_the_payment_once(client, pending_payment, fake_stripe):
    send_event(client, AUTHORIZED_EVENT, pending_payment.order_id)
    after_first = Payment.objects.values().get()
    fake_stripe.calls.clear()

    assert send_event(client, AUTHORIZED_EVENT, pending_payment.order_id) == 204

    assert Payment.objects.values().get() == after_first
    assert fake_stripe.calls == []


@pytest.mark.parametrize(
    "sign",
    [
        pytest.param(lambda body: None, id="sans signature"),
        pytest.param(lambda body: "n'importe quoi", id="signature illisible"),
        pytest.param(lambda body: f"t={int(time.time())},v1=signé", id="signature accentuée"),
        pytest.param(lambda body: signature_of(body, "autre-secret"), id="autre secret"),
        pytest.param(lambda body: signature_of(body + " "), id="contenu modifié"),
        pytest.param(lambda body: signature_of(body, timestamp=int(time.time()) - 600), id="rejoué 10 minutes après"),
    ],
)
def test_a_badly_signed_webhook_is_refused(client, pending_payment, sign):
    body = event_body(AUTHORIZED_EVENT, {"order_id": str(pending_payment.order_id)})

    assert send(client, body, sign(body)) == 400
    assert status_of(pending_payment) == PaymentStatus.PENDING


def test_without_a_configured_secret_every_webhook_is_refused(client, pending_payment, settings):
    settings.STRIPE_WEBHOOK_SECRET = ""
    body = event_body(AUTHORIZED_EVENT, {"order_id": str(pending_payment.order_id)})

    assert send(client, body, signature_of(body, secret="")) == 400
    assert status_of(pending_payment) == PaymentStatus.PENDING


def test_a_signed_body_that_is_not_json_is_refused(client):
    assert send(client, "{", signature_of("{")) == 400


def test_a_late_authorization_does_not_revive_a_canceled_payment(client, pending_payment, fake_stripe):
    fake_stripe.payment_intents["pi_1"]["status"] = "canceled"

    assert send_event(client, AUTHORIZED_EVENT, pending_payment.order_id) == 204
    assert status_of(pending_payment) == PaymentStatus.PENDING


def test_a_late_refusal_does_not_undo_an_authorization(client, pending_payment):
    pending_payment.record_result(PaymentResult.authorized("pi_1"))

    assert send_event(client, FAILED_EVENT, pending_payment.order_id) == 204
    assert status_of(pending_payment) == PaymentStatus.AUTHORIZED


def test_a_payment_of_the_mock_is_left_alone(client, fake_stripe):
    payment = Payment.start(uuid4(), Decimal("27.30"), "mock")

    assert send_event(client, AUTHORIZED_EVENT, payment.order_id) == 204
    assert status_of(payment) == PaymentStatus.PENDING


@pytest.mark.parametrize("metadata", [{}, {"order_id": "123"}, {"order_id": str(uuid4())}])
def test_an_unknown_payment_is_ignored(client, pending_payment, metadata):
    body = event_body(AUTHORIZED_EVENT, metadata)

    assert send(client, body, signature_of(body)) == 204
    assert status_of(pending_payment) == PaymentStatus.PENDING


def test_another_event_is_ignored(client, pending_payment):
    assert send_event(client, "payment_intent.created", pending_payment.order_id) == 204
    assert status_of(pending_payment) == PaymentStatus.PENDING


def test_stripe_resends_the_webhook_when_its_status_cannot_be_read(client, pending_payment, fake_stripe):
    fake_stripe.outages = ["retrieve"]

    assert send_event(client, AUTHORIZED_EVENT, pending_payment.order_id) == 503
    assert status_of(pending_payment) == PaymentStatus.PENDING
    assert send_event(client, AUTHORIZED_EVENT, pending_payment.order_id) == 204
    assert status_of(pending_payment) == PaymentStatus.AUTHORIZED


def test_only_post_is_accepted(client):
    assert client.get("/webhooks/stripe").status_code == 405
