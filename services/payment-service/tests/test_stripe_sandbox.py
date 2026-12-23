"""Les mêmes cas face au vrai Stripe, avec la clé de test de son propre sandbox. Ignorés sans `STRIPE_API_KEY`."""

import os
from decimal import Decimal
from uuid import uuid4

import pytest
from fake_stripe import DECLINED_CARD

from payments.providers import AlreadyPaidError, PaymentOutcome, PaymentRequest, PaymentResult
from payments.stripe_provider import TEST_KEY_PREFIXES, StripePaymentProvider

API_KEY = os.environ.get("STRIPE_API_KEY", "")

pytestmark = pytest.mark.skipif(
    not API_KEY.startswith(TEST_KEY_PREFIXES), reason="STRIPE_API_KEY ne contient pas de clé de test Stripe"
)


@pytest.fixture
def request_to_pay():
    return PaymentRequest(idempotency_key=uuid4(), order_id=uuid4(), amount=Decimal("27.30"))


def test_the_same_request_twice_gives_the_same_payment_which_can_no_longer_be_canceled(request_to_pay):
    provider = StripePaymentProvider(API_KEY, "pm_card_visa")

    first_answer = provider.authorize(request_to_pay)

    assert first_answer.outcome is PaymentOutcome.AUTHORIZED
    assert provider.authorize(request_to_pay) == first_answer
    with pytest.raises(AlreadyPaidError):
        provider.cancel(request_to_pay)


def test_a_payment_canceled_before_being_paid_is_never_authorized(request_to_pay):
    provider = StripePaymentProvider(API_KEY, "pm_card_visa")

    assert provider.cancel(request_to_pay)
    assert provider.cancel(request_to_pay)
    assert provider.authorize(request_to_pay) == PaymentResult.error("CANCELED")


def test_a_declined_card(request_to_pay):
    result = StripePaymentProvider(API_KEY, DECLINED_CARD).authorize(request_to_pay)

    assert (result.outcome, result.reason) == (PaymentOutcome.DECLINED, "INSUFFICIENT_FUNDS")


def test_a_card_that_requires_3d_secure_is_declined(request_to_pay):
    result = StripePaymentProvider(API_KEY, "pm_card_threeDSecure2Required").authorize(request_to_pay)

    assert result.outcome is PaymentOutcome.DECLINED
