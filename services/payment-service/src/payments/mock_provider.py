"""Faux prestataire de paiement, pour les tests et la démonstration : aucun appel réseau."""

from decimal import Decimal

from payments.providers import PaymentProvider, PaymentRequest, PaymentResult

# Au-dessus des commandes habituelles, et atteignables en ajoutant des articles au panier pendant la démonstration.
CARD_LIMIT = Decimal("100.00")
TIMEOUT_THRESHOLD = Decimal("200.00")


class MockPaymentProvider(PaymentProvider):
    """
    Répond d'après le montant seul : la même demande reçoit toujours la même réponse, quel que soit le pod.

    Jusqu'à `CARD_LIMIT` compris : autorisé. Jusqu'à `TIMEOUT_THRESHOLD` compris : refusé. Au-delà : timeout.
    """

    name = "mock"

    def authorize(self, request: PaymentRequest) -> PaymentResult:
        if request.amount > TIMEOUT_THRESHOLD:
            # Rendu tout de suite, sans attendre un vrai délai.
            return PaymentResult.error("TIMEOUT")
        if request.amount > CARD_LIMIT:
            return PaymentResult.declined("CARD_LIMIT_EXCEEDED")
        return PaymentResult.authorized(f"mock_{request.idempotency_key}")

    def cancel(self, request: PaymentRequest) -> bool:
        # Un timeout du Mock n'a jamais rien bloqué.
        return True
