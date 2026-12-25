import socket
from decimal import Decimal
from uuid import uuid4

import pytest
from django.core.exceptions import ImproperlyConfigured

from payments.mock_provider import MockPaymentProvider
from payments.models import Payment, PaymentStatus
from payments.provider_selection import configured_payment_provider
from payments.providers import PaymentOutcome, PaymentRequest


def request_for(amount: str) -> PaymentRequest:
    return PaymentRequest(idempotency_key=uuid4(), order_id=uuid4(), amount=Decimal(amount))


@pytest.mark.parametrize(
    ("amount", "expected_outcome", "expected_reason"),
    [
        ("0.01", PaymentOutcome.AUTHORIZED, ""),
        ("100.00", PaymentOutcome.AUTHORIZED, ""),
        ("100.01", PaymentOutcome.DECLINED, "CARD_LIMIT_EXCEEDED"),
        ("200.00", PaymentOutcome.DECLINED, "CARD_LIMIT_EXCEEDED"),
        ("200.01", PaymentOutcome.ERROR, "TIMEOUT"),
    ],
)
def test_the_amount_decides_the_answer(amount, expected_outcome, expected_reason):
    result = MockPaymentProvider().authorize(request_for(amount))

    assert (result.outcome, result.reason) == (expected_outcome, expected_reason)


@pytest.mark.parametrize("amount", ["27.30", "150.00", "250.00"])
def test_the_same_request_gets_the_same_answer_from_another_instance(amount):
    request = request_for(amount)

    first_answer = MockPaymentProvider().authorize(request)
    second_answer = MockPaymentProvider().authorize(request)

    assert first_answer == second_answer


def test_two_payments_have_different_references():
    provider = MockPaymentProvider()

    first, second = provider.authorize(request_for("27.30")), provider.authorize(request_for("27.30"))

    assert first.provider_reference != second.provider_reference


def test_the_mock_never_opens_a_connection(monkeypatch):
    def refuse_connection(*args, **kwargs):
        raise AssertionError("Le Mock a tenté une connexion réseau.")

    monkeypatch.setattr(socket, "socket", refuse_connection)

    for amount in ("27.30", "150.00", "250.00"):
        MockPaymentProvider().authorize(request_for(amount))


@pytest.mark.django_db
@pytest.mark.parametrize(
    ("amount", "expected_status"),
    [
        ("27.30", PaymentStatus.AUTHORIZED),
        ("150.00", PaymentStatus.DECLINED),
        ("250.00", PaymentStatus.PENDING),
    ],
)
def test_each_answer_is_recorded_on_the_payment(amount, expected_status):
    provider = configured_payment_provider()
    payment = Payment.start(uuid4(), Decimal(amount), provider.name)

    payment.record_result(provider.authorize(payment.to_request()))

    assert Payment.objects.get(pk=payment.pk).status == expected_status


def test_the_configuration_selects_the_provider(settings):
    settings.PAYMENT_PROVIDER = "mock"

    assert isinstance(configured_payment_provider(), MockPaymentProvider)


@pytest.mark.parametrize("name", ["", "Mock", "paypal"])
def test_an_unknown_provider_is_an_error(settings, name):
    settings.PAYMENT_PROVIDER = name

    with pytest.raises(ImproperlyConfigured, match="Valeurs possibles : mock, stripe"):
        configured_payment_provider()
