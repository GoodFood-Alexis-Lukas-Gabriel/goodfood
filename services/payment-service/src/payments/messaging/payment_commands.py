"""Traite `InitiatePayment`, la demande de paiement envoyée par la Saga."""

import logging
import time
from decimal import Decimal
from uuid import UUID, uuid4

from django.core.exceptions import ValidationError
from django.db import IntegrityError, transaction
from django.utils import timezone

from payments.messaging.envelope import MessageEnvelope, UnprocessableMessageError
from payments.messaging.topology import PAYMENT_AUTHORIZED_KEY, PAYMENT_FAILED_KEY
from payments.metrics import PROVIDER_DURATION
from payments.models import OutboxMessage, Payment, PaymentStatus, ProcessedMessage
from payments.providers import AlreadyPaidError, PaymentOutcome, PaymentProvider, PaymentResult

logger = logging.getLogger(__name__)


class ProviderUnavailableError(Exception):
    """Le prestataire n'a pas donné de réponse sûre : réessayer plus tard."""


def handle_payment_command(body: bytes, provider: PaymentProvider, is_last_attempt: bool) -> bool:
    """
    Paie la commande demandée et prépare la réponse à la Saga. Rend False si le message avait déjà été traité.

    Lève `UnprocessableMessageError` si réessayer ne sert à rien. Toute autre exception est passagère.
    """
    command = MessageEnvelope.from_body(body)
    amount = requested_amount(command)
    if ProcessedMessage.objects.filter(pk=command.event_id).exists():
        logger.info("Message %s déjà traité : ignoré", command.event_id)
        return False

    # Enregistré avant l'appel au prestataire : après un arrêt brutal, l'essai suivant reprend la même clé
    # d'idempotence, donc le client n'est pas débité deux fois.
    payment = find_or_start_payment(command.order_id, amount, provider.name)
    # Un paiement déjà clos ne rappelle pas le prestataire : sa réponse est seulement republiée.
    result = authorize(payment, provider) if payment.status == PaymentStatus.PENDING else None
    provider_unavailable = result is not None and result.outcome is PaymentOutcome.ERROR
    if provider_unavailable and not is_last_attempt:
        raise ProviderUnavailableError(result.reason)
    return settle_and_answer(command, payment.pk, provider, result)


def requested_amount(command: MessageEnvelope) -> Decimal:
    if (command.event_type, command.event_version) != ("InitiatePayment", 1):
        raise UnprocessableMessageError("Type ou version de message inconnu")
    if command.payload.keys() != {"amount", "currency"}:
        raise UnprocessableMessageError("Contenu d'InitiatePayment invalide")

    amount = command.payload["amount"]
    # type() et non isinstance() : pour Python, True est aussi un entier.
    amount_is_a_number = type(amount) in (int, Decimal)
    if not amount_is_a_number or command.payload["currency"] != "EUR":
        raise UnprocessableMessageError("Montant ou devise invalide")
    return Decimal(amount)


def find_or_start_payment(order_id: UUID, amount: Decimal, provider_name: str) -> Payment:
    payment = Payment.objects.filter(order_id=order_id).first()
    if payment is None:
        try:
            return Payment.start(order_id, amount, provider_name)
        except (ValidationError, IntegrityError) as error:
            # Soit un autre consommateur vient de créer ce paiement, soit le montant est invalide.
            payment = Payment.objects.filter(order_id=order_id).first()
            if payment is None:
                raise UnprocessableMessageError("Montant refusé") from error

    if payment.amount != amount:
        raise UnprocessableMessageError("La commande a déjà un paiement d'un autre montant")
    return payment


def authorize(payment: Payment, provider: PaymentProvider) -> PaymentResult:
    if payment.provider != provider.name:
        # PAYMENT_PROVIDER a changé pendant les essais. L'ancien prestataire a peut-être déjà pris l'argent :
        # le demander aussi au nouveau pourrait faire payer deux fois.
        return PaymentResult.error("PROVIDER_CHANGED")

    started_at = time.perf_counter()
    result = provider.authorize(payment.to_request())
    PROVIDER_DURATION.labels(provider.name, result.outcome.value).observe(time.perf_counter() - started_at)
    return result


@transaction.atomic
def settle_and_answer(
    command: MessageEnvelope, payment_id: UUID, provider: PaymentProvider, result: PaymentResult | None
) -> bool:
    """
    Enregistre ensemble le statut du paiement, le message traité et la réponse : tout, ou rien.

    `result` vaut None pour un paiement déjà clos. Rend False si le message avait déjà été traité.
    """
    # Verrou : deux consommateurs qui traitent la même commande passent ici l'un après l'autre.
    payment = Payment.objects.select_for_update().get(pk=payment_id)
    # Second contrôle : un doublon a pu être traité depuis le premier.
    if ProcessedMessage.objects.filter(pk=command.event_id).exists():
        return False

    if payment.status == PaymentStatus.PENDING:
        if result.outcome is PaymentOutcome.ERROR:
            # Sous le verrou : un autre consommateur ne peut pas enregistrer un succès pendant l'annulation.
            close_uncertain_payment(payment, provider, result.reason)
        else:
            payment.record_result(result)
    record_answer(command, payment)
    return True


def close_uncertain_payment(payment: Payment, provider: PaymentProvider, reason: str) -> None:
    """Annule le paiement. S'il était en fait passé, l'enregistre : un client débité garde sa commande."""
    try:
        is_canceled = payment.provider == provider.name and provider.cancel(payment.to_request())
    except AlreadyPaidError as error:
        payment.record_result(PaymentResult.authorized(error.provider_reference))
        return

    if not is_canceled:
        logger.error(
            "Paiement %s abandonné sans annulation confirmée chez %s : à vérifier à la main (commande %s)",
            payment.pk,
            payment.provider,
            payment.order_id,
        )
    payment.give_up(reason)


def record_answer(command: MessageEnvelope, payment: Payment) -> None:
    """Marque la demande comme traitée et met la réponse dans l'outbox. À appeler dans une transaction."""
    if payment.status == PaymentStatus.AUTHORIZED:
        event_type, routing_key = "PaymentAuthorized", PAYMENT_AUTHORIZED_KEY
        payload = {"paymentId": str(payment.pk)}
    else:
        event_type, routing_key = "PaymentFailed", PAYMENT_FAILED_KEY
        payload = {"paymentId": str(payment.pk), "failure": payment.status, "reason": payment.failure_reason}

    answer = MessageEnvelope(
        event_id=uuid4(),
        event_type=event_type,
        event_version=1,
        correlation_id=command.correlation_id,
        order_id=payment.order_id,
        occurred_at=timezone.now(),
        payload=payload,
    )
    ProcessedMessage.objects.create(event_id=command.event_id)
    OutboxMessage.objects.create(id=answer.event_id, routing_key=routing_key, body=answer.to_json())
    logger.info(
        "Paiement %s : %s (commande %s, corrélation %s)",
        payment.pk,
        payment.status,
        payment.order_id,
        command.correlation_id,
    )
