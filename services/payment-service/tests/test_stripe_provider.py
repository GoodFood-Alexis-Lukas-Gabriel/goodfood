"""Prestataire Stripe face à un faux serveur Stripe local. Le vrai Stripe : `test_stripe_sandbox.py`."""

import json
import logging
from decimal import Decimal
from uuid import UUID, uuid4

import pytest
from django.core.exceptions import ImproperlyConfigured
from fake_stripe import DECLINED_CARD, FakeStripe

from payments.messaging.payment_commands import ProviderUnavailableError, handle_payment_command
from payments.mock_provider import MockPaymentProvider
from payments.models import OutboxMessage, Payment, PaymentStatus
from payments.provider_selection import configured_payment_provider
from payments.providers import PaymentOutcome, PaymentRequest, PaymentResult
from payments.stripe_provider import StripePaymentProvider


@pytest.fixture
def fake_stripe():
    with FakeStripe() as server:
        yield server


@pytest.fixture
def provider(fake_stripe):
    return provider_for(fake_stripe)


def provider_for(fake_stripe: FakeStripe, payment_method: str = "pm_card_visa") -> StripePaymentProvider:
    return StripePaymentProvider("cle-de-test", payment_method, fake_stripe.url)


def new_request(amount: str = "27.30") -> PaymentRequest:
    return PaymentRequest(idempotency_key=uuid4(), order_id=uuid4(), amount=Decimal(amount))


def test_an_authorization_holds_the_amount_without_capturing_it(fake_stripe, provider):
    request = new_request("27.30")

    result = provider.authorize(request)

    assert result == PaymentResult.authorized("pi_1")
    payment_intent = fake_stripe.payment_intents["pi_1"]
    assert (payment_intent["amount"], payment_intent["currency"]) == ("2730", "eur")
    assert (payment_intent["capture_method"], payment_intent["status"]) == ("manual", "requires_capture")
    assert payment_intent["metadata[order_id]"] == str(request.order_id)


def test_a_declined_card_is_a_refusal_even_when_asked_again(fake_stripe):
    provider = provider_for(fake_stripe, DECLINED_CARD)
    request = new_request()

    answers = [provider.authorize(request), provider.authorize(request)]

    assert answers == [PaymentResult.declined("INSUFFICIENT_FUNDS", "pi_1")] * 2


def test_the_same_request_twice_creates_one_payment(fake_stripe, provider):
    request = new_request()

    assert provider.authorize(request) == provider.authorize(request)
    assert len(fake_stripe.payment_intents) == 1
    assert fake_stripe.calls.count("confirm") == 1


def test_a_lost_confirmation_is_settled_by_reading_the_status(fake_stripe, provider):
    fake_stripe.lost_responses = ["confirm"]

    assert provider.authorize(new_request()) == PaymentResult.authorized("pi_1")


@pytest.mark.parametrize("operation", ["create", "retrieve"])
def test_a_failure_is_an_error_and_the_retry_reuses_the_payment(fake_stripe, provider, operation):
    fake_stripe.lost_responses = [operation]
    request = new_request()

    assert provider.authorize(request).outcome is PaymentOutcome.ERROR
    assert provider.authorize(request) == PaymentResult.authorized("pi_1")
    assert len(fake_stripe.payment_intents) == 1


def test_an_outage_is_neither_a_success_nor_a_refusal(fake_stripe, provider):
    fake_stripe.outages = ["confirm"]

    assert provider.authorize(new_request()).outcome is PaymentOutcome.ERROR


def test_a_slow_answer_is_an_error(fake_stripe, monkeypatch):
    monkeypatch.setattr("payments.stripe_provider.REQUEST_TIMEOUT_SECONDS", 0.1)
    fake_stripe.response_delay_seconds = 0.5

    assert provider_for(fake_stripe).authorize(new_request()) == PaymentResult.error("APIConnectionError")


def test_a_canceled_payment_is_never_authorized_again(fake_stripe, provider):
    """Rejouer la clé rendrait l'ancienne réponse, « autorisé » : le statut actuel doit l'emporter."""
    request = new_request()
    provider.authorize(request)

    assert provider.cancel(request)
    assert provider.cancel(request)

    assert fake_stripe.payment_intents["pi_1"]["status"] == "canceled"
    assert provider.authorize(request) == PaymentResult.error("CANCELED")


def test_a_failed_cancellation_is_reported(fake_stripe, provider):
    fake_stripe.outages = ["cancel"]

    assert not provider.cancel(new_request())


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


@pytest.mark.django_db
def test_the_saga_receives_the_answer_of_stripe(provider):
    handle_payment_command(initiate_payment(), provider, is_last_attempt=False)

    payment = Payment.objects.get()
    assert (payment.status, payment.provider, payment.provider_reference) == (
        PaymentStatus.AUTHORIZED,
        "stripe",
        "pi_1",
    )
    assert OutboxMessage.objects.get().body["eventType"] == "PaymentAuthorized"


@pytest.mark.django_db
def test_an_abandoned_payment_releases_the_held_amount(fake_stripe, provider):
    """Service arrêté après l'accord de Stripe, puis Stripe injoignable au dernier essai."""
    order_id = uuid4()
    interrupted_payment = Payment.start(order_id, Decimal("27.30"), provider.name)
    provider.authorize(interrupted_payment.to_request())
    assert fake_stripe.payment_intents["pi_1"]["status"] == "requires_capture"
    fake_stripe.outages = ["retrieve"]

    handle_payment_command(initiate_payment(order_id), provider, is_last_attempt=True)

    assert Payment.objects.get().status == PaymentStatus.UNAVAILABLE
    assert fake_stripe.payment_intents["pi_1"]["status"] == "canceled"


@pytest.mark.django_db
def test_an_unconfirmed_cancellation_is_logged(fake_stripe, provider, monkeypatch, caplog):
    monkeypatch.setattr(logging.getLogger("payments"), "propagate", True)
    fake_stripe.outages = ["confirm", "cancel"]

    handle_payment_command(initiate_payment(), provider, is_last_attempt=True)

    assert Payment.objects.get().status == PaymentStatus.UNAVAILABLE
    assert "à vérifier à la main" in caplog.text


@pytest.mark.django_db
def test_switching_to_the_mock_does_not_pay_a_pending_payment_twice(fake_stripe, provider):
    command, next_command = initiate_payment(), initiate_payment()
    fake_stripe.outages = ["confirm"]
    with pytest.raises(ProviderUnavailableError):
        handle_payment_command(command, provider, is_last_attempt=False)

    mock = MockPaymentProvider()
    handle_payment_command(command, mock, is_last_attempt=True)
    handle_payment_command(next_command, mock, is_last_attempt=False)

    statuses = Payment.objects.order_by("created_at").values_list("provider", "status")
    assert list(statuses) == [("stripe", PaymentStatus.UNAVAILABLE), ("mock", PaymentStatus.AUTHORIZED)]


@pytest.mark.parametrize("prefix", ["sk_test_", "rk_test_"])
def test_the_configuration_selects_stripe_with_a_test_key(settings, prefix):
    settings.PAYMENT_PROVIDER = "stripe"
    settings.STRIPE_API_KEY = f"{prefix}x"

    assert isinstance(configured_payment_provider(), StripePaymentProvider)


@pytest.mark.parametrize("key", ["", "sk_live_x", "pk_test_x"])
def test_any_other_key_is_refused_without_being_shown(settings, key):
    settings.PAYMENT_PROVIDER = "stripe"
    settings.STRIPE_API_KEY = key

    with pytest.raises(ImproperlyConfigured) as raised:
        configured_payment_provider()
    assert not key or key not in str(raised.value)
