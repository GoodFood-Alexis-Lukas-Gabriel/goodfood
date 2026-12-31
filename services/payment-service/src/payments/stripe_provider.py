"""Prestataire Stripe, en Sandbox/Test uniquement."""

import stripe
from django.conf import settings
from django.core.exceptions import ImproperlyConfigured

from payments.providers import AlreadyPaidError, PaymentProvider, PaymentRequest, PaymentResult

TEST_KEY_PREFIXES = ("sk_test_", "rk_test_")
# Une demande enchaîne au plus 7 appels (4 pour autoriser, 3 pour annuler). Leur total doit rester sous le délai de
# battement de RabbitMQ, 60 s par défaut : au-delà, le broker coupe la connexion.
REQUEST_TIMEOUT_SECONDS = 7


class StripePaymentProvider(PaymentProvider):
    """
    Autorise et prélève en une fois (`capture_method="automatic"`).

    Rejouer une clé d'idempotence rend l'ancienne réponse de Stripe, même si le paiement a changé depuis. La clé sert
    donc à retrouver le paiement, et son statut est toujours relu avant de décider.
    """

    name = "stripe"

    def __init__(self, api_key: str, payment_method: str, api_base: str = stripe.DEFAULT_API_BASE):
        self._payment_method = payment_method
        self._payment_intents = stripe.StripeClient(
            api_key,
            base_addresses={"api": api_base},
            http_client=stripe.RequestsClient(timeout=REQUEST_TIMEOUT_SECONDS),
            # Les nouveaux essais sont déjà faits, et comptés, par la file .retry.
            max_network_retries=0,
        ).v1.payment_intents

    def authorize(self, request: PaymentRequest) -> PaymentResult:
        try:
            payment_intent = self._find_or_create(request)
            if payment_intent.status == "requires_confirmation":
                payment_intent = self._confirm(payment_intent.id)
        except stripe.CardError as error:
            return declined(error.error, error.error.payment_intent.id)
        except stripe.StripeError as error:
            return PaymentResult.error(type(error).__name__)

        return result_of(payment_intent)

    def read_result(self, payment_intent_id: str) -> PaymentResult:
        """Le résultat actuel d'un paiement déjà demandé. Lève `StripeError` si Stripe ne répond pas."""
        return result_of(self._payment_intents.retrieve(payment_intent_id))

    def cancel(self, request: PaymentRequest) -> bool:
        try:
            payment_intent = self._find_or_create(request)
            if payment_intent.status == "succeeded":
                raise AlreadyPaidError(payment_intent.id)
            if payment_intent.status != "canceled":
                payment_intent = self._payment_intents.cancel(payment_intent.id)
        except stripe.StripeError:
            return False
        return payment_intent.status == "canceled"

    def _confirm(self, payment_intent_id: str) -> stripe.PaymentIntent:
        """
        Sans clé d'idempotence : avec une clé, une erreur 500 de Stripe serait rejouée à chaque nouvel essai.

        Pas de double débit : un PaymentIntent n'est prélevé qu'une fois, même confirmé deux fois.
        """
        try:
            return self._payment_intents.confirm(
                payment_intent_id,
                # Le client n'est plus devant son écran : une carte qui exige 3-D Secure est refusée.
                {"error_on_requires_action": True},
            )
        except stripe.CardError:
            raise
        except stripe.StripeError:
            # La réponse est perdue, mais le paiement a peut-être été accepté : relire son statut avant de conclure.
            return self._payment_intents.retrieve(payment_intent_id)

    def _find_or_create(self, request: PaymentRequest) -> stripe.PaymentIntent:
        """Le paiement de cette demande, avec son statut actuel. Le créer ne prélève encore rien."""
        amount_in_cents = int(request.amount * 100)
        created = self._payment_intents.create(
            {
                "amount": amount_in_cents,
                "currency": "eur",
                "capture_method": "automatic",
                # Les moyens de paiement acceptés se règlent dans le tableau de bord Stripe. Aucun ne doit renvoyer le
                # client vers un autre site : il n'est plus devant son écran.
                "automatic_payment_methods": {"enabled": True, "allow_redirects": "never"},
                "payment_method": self._payment_method,
                "metadata": {"order_id": str(request.order_id)},
            },
            {"idempotency_key": f"{request.idempotency_key}-create"},
        )
        return self._payment_intents.retrieve(created.id)


def result_of(payment_intent: stripe.PaymentIntent) -> PaymentResult:
    if payment_intent.status == "succeeded":
        return PaymentResult.authorized(payment_intent.id)
    if payment_intent.status == "requires_payment_method":
        return declined(payment_intent.last_payment_error, payment_intent.id)
    return PaymentResult.error(payment_intent.status.upper())


def declined(card_error: stripe.ErrorObject, provider_reference: str) -> PaymentResult:
    # Stripe n'envoie pas toujours `decline_code` (carte expirée, par exemple), et lire un champ absent lève une erreur.
    reason = getattr(card_error, "decline_code", None) or card_error.code
    return PaymentResult.declined(reason.upper(), provider_reference)


def configured_stripe_provider() -> StripePaymentProvider:
    if not settings.STRIPE_API_KEY.startswith(TEST_KEY_PREFIXES):
        # La clé reçue n'est pas affichée : elle finirait dans les logs.
        raise ImproperlyConfigured("STRIPE_API_KEY doit être une clé de test Stripe (sk_test_… ou rk_test_…).")
    return StripePaymentProvider(settings.STRIPE_API_KEY, settings.STRIPE_PAYMENT_METHOD)
