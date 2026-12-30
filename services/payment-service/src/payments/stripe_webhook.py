"""Webhooks de Stripe : ils débloquent un paiement dont la réponse s'est perdue."""

import logging
from uuid import UUID

import stripe
from django.conf import settings
from django.db import transaction
from django.http import HttpRequest, HttpResponse
from django.views.decorators.http import require_POST

from payments.models import Payment, PaymentStatus
from payments.stripe_provider import StripePaymentProvider, configured_stripe_provider

logger = logging.getLogger(__name__)

# Montant prélevé, ou carte refusée.
SETTLING_EVENTS = {"payment_intent.succeeded", "payment_intent.payment_failed"}


@require_POST
def stripe_webhook(request: HttpRequest) -> HttpResponse:
    """Seule route sans JWT du service, car Stripe n'en envoie pas : la signature est sa seule protection."""
    try:
        event = stripe.Webhook.construct_event(
            request.body, request.headers.get("Stripe-Signature"), settings.STRIPE_WEBHOOK_SECRET
        )
    except (ValueError, TypeError, stripe.SignatureVerificationError):
        # TypeError : la signature contient un caractère accentué, que `hmac.compare_digest` ne sait pas comparer.
        # Sans le texte de l'erreur : la bibliothèque peut y mettre la fin du secret.
        logger.warning("Webhook Stripe refusé : signature ou contenu invalide")
        return HttpResponse(status=400)

    if event.type in SETTLING_EVENTS:
        try:
            settle_pending_payment(event.data.object)
        except stripe.StripeError as error:
            logger.warning("Statut Stripe illisible (%s) : Stripe renverra le webhook", type(error).__name__)
            return HttpResponse(status=503)
    return HttpResponse(status=204)


@transaction.atomic
def settle_pending_payment(payment_intent: stripe.PaymentIntent) -> None:
    """
    Enregistre le statut actuel chez Stripe, et non celui du webhook, qui peut arriver en double ou en retard.

    Rien n'est publié ici : la réponse à la Saga part quand `InitiatePayment` est traité ou réessayé.
    """
    order_id = order_id_of(payment_intent)
    # Verrou : le traitement d'InitiatePayment ne peut pas annuler ce paiement pendant la lecture du statut.
    payment = (
        Payment.objects.select_for_update()
        .filter(order_id=order_id, provider=StripePaymentProvider.name, status=PaymentStatus.PENDING)
        .first()
    )
    if payment is None:
        logger.info("Webhook Stripe ignoré : aucun paiement en attente pour la commande %s", order_id)
        return

    payment.record_result(configured_stripe_provider().read_result(payment_intent.id))
    logger.info("Webhook Stripe : paiement %s, statut %s (commande %s)", payment.pk, payment.status, order_id)


def order_id_of(payment_intent: stripe.PaymentIntent) -> UUID | None:
    """La commande notée par `StripePaymentProvider`. None si le paiement ne vient pas de lui."""
    metadata = payment_intent.to_dict().get("metadata") or {}
    try:
        return UUID(metadata.get("order_id", ""))
    except ValueError:
        return None
