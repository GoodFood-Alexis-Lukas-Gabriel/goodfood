from concurrent.futures import ThreadPoolExecutor
from decimal import Decimal
from uuid import uuid4

import pytest
from django.core.exceptions import ValidationError
from django.core.management import call_command
from django.db import IntegrityError, connection, transaction

from payments.models import Payment, PaymentAlreadySettledError, PaymentStatus
from payments.providers import PaymentProvider, PaymentRequest, PaymentResult

AMOUNT = Decimal("27.30")


class ScriptedProvider(PaymentProvider):
    """Rend les réponses données, dans l'ordre, et garde les demandes reçues."""

    name = "scripted"

    def __init__(self, *results: PaymentResult):
        self._results = list(results)
        self.requests: list[PaymentRequest] = []

    def authorize(self, request: PaymentRequest) -> PaymentResult:
        self.requests.append(request)
        return self._results.pop(0)


def start_payment(amount: Decimal = AMOUNT) -> Payment:
    return Payment.start(uuid4(), amount, ScriptedProvider.name)


@pytest.mark.django_db
def test_a_success_keeps_the_provider_reference():
    payment = start_payment()

    payment.record_result(PaymentResult.authorized("ref-1"))

    saved = Payment.objects.get(pk=payment.pk)
    assert (saved.status, saved.provider_reference, saved.amount) == (PaymentStatus.AUTHORIZED, "ref-1", AMOUNT)


@pytest.mark.django_db
def test_a_refusal_keeps_its_reason():
    payment = start_payment()

    payment.record_result(PaymentResult.declined("INSUFFICIENT_FUNDS"))

    saved = Payment.objects.get(pk=payment.pk)
    assert (saved.status, saved.decline_reason) == (PaymentStatus.DECLINED, "INSUFFICIENT_FUNDS")


@pytest.mark.django_db
def test_an_error_leaves_the_payment_pending_and_the_retry_uses_the_same_key():
    payment = start_payment()
    provider = ScriptedProvider(PaymentResult.error("TIMEOUT"), PaymentResult.authorized("ref-1"))

    payment.record_result(provider.authorize(payment.to_request()))
    assert Payment.objects.get(pk=payment.pk).status == PaymentStatus.PENDING

    payment.record_result(provider.authorize(payment.to_request()))
    assert Payment.objects.get(pk=payment.pk).status == PaymentStatus.AUTHORIZED
    first_request, retry = provider.requests
    assert first_request.idempotency_key == retry.idempotency_key


@pytest.mark.django_db
def test_a_settled_payment_does_not_change_anymore():
    payment = start_payment()
    payment.record_result(PaymentResult.authorized("ref-1"))

    with pytest.raises(PaymentAlreadySettledError):
        payment.record_result(PaymentResult.declined("LATE_ANSWER"))

    assert Payment.objects.get(pk=payment.pk).status == PaymentStatus.AUTHORIZED


@pytest.mark.django_db
@pytest.mark.parametrize("amount", ["0", "-1.00", "10.001", "100000000.00", "NaN"])
def test_an_invalid_amount_is_refused(amount):
    with pytest.raises(ValidationError):
        start_payment(Decimal(amount))

    assert not Payment.objects.exists()


@pytest.mark.django_db
def test_a_second_payment_for_the_same_order_is_refused():
    payment = start_payment()

    with pytest.raises(ValidationError):
        Payment.start(payment.order_id, AMOUNT, ScriptedProvider.name)


@pytest.mark.django_db(transaction=True)
def test_simultaneous_requests_create_one_payment():
    order_id = uuid4()

    def try_to_start(_) -> bool:
        try:
            Payment.start(order_id, AMOUNT, ScriptedProvider.name)
            return True
        except (ValidationError, IntegrityError):
            return False
        finally:
            connection.close()

    with ThreadPoolExecutor(max_workers=8) as pool:
        created = list(pool.map(try_to_start, range(8)))

    assert created.count(True) == 1
    assert Payment.objects.filter(order_id=order_id).count() == 1


@pytest.mark.django_db
@pytest.mark.parametrize(
    "invalid_values",
    [
        {"amount": Decimal("0")},
        {"status": "UNKNOWN"},
        {"status": PaymentStatus.AUTHORIZED, "provider_reference": ""},
    ],
)
def test_the_database_refuses_what_bypasses_the_model(invalid_values):
    payment = start_payment()

    with pytest.raises(IntegrityError), transaction.atomic():
        Payment.objects.filter(pk=payment.pk).update(**invalid_values)


@pytest.mark.django_db
def test_no_card_data_column_exists():
    """Une colonne ajoutée fait échouer ce test : vérifier qu'elle ne contient aucune donnée de carte."""
    with connection.cursor() as cursor:
        columns = {column.name for column in connection.introspection.get_table_description(cursor, "payments")}

    assert columns == {
        "id",
        "order_id",
        "amount",
        "status",
        "provider",
        "provider_reference",
        "decline_reason",
        "created_at",
        "updated_at",
    }


@pytest.mark.django_db
def test_migrations_match_the_models():
    call_command("makemigrations", "--check", "--dry-run")
