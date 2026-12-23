"""Ce que Payment Service attend d'un prestataire de paiement, quel qu'il soit (Mock ou Stripe)."""

from abc import ABC, abstractmethod
from dataclasses import dataclass
from decimal import Decimal
from enum import Enum
from uuid import UUID


@dataclass(frozen=True)
class PaymentRequest:
    """Demande envoyée au prestataire. Elle n'a volontairement aucun champ pour une carte."""

    # La même à chaque nouvel essai d'un paiement : le prestataire reconnaît la demande et ne débite pas deux fois.
    idempotency_key: UUID
    order_id: UUID
    # En euros, deux décimales au plus.
    amount: Decimal


class PaymentOutcome(Enum):
    # Accepté et prélevé : il n'y a pas de capture séparée.
    AUTHORIZED = "AUTHORIZED"
    DECLINED = "DECLINED"
    # Timeout ou panne : on ne sait pas si le paiement est passé. Ni un succès, ni un refus.
    ERROR = "ERROR"


@dataclass(frozen=True)
class PaymentResult:
    """Réponse commune à tous les prestataires. À créer avec `authorized`, `declined` ou `error`."""

    outcome: PaymentOutcome
    provider_reference: str = ""
    reason: str = ""

    @classmethod
    def authorized(cls, provider_reference: str) -> "PaymentResult":
        return cls(PaymentOutcome.AUTHORIZED, provider_reference=provider_reference)

    @classmethod
    def declined(cls, reason: str, provider_reference: str = "") -> "PaymentResult":
        return cls(PaymentOutcome.DECLINED, provider_reference=provider_reference, reason=reason)

    @classmethod
    def error(cls, reason: str) -> "PaymentResult":
        return cls(PaymentOutcome.ERROR, reason=reason)


class AlreadyPaidError(Exception):
    """L'argent a déjà été prélevé : la demande ne peut plus être annulée."""

    def __init__(self, provider_reference: str):
        super().__init__(provider_reference)
        self.provider_reference = provider_reference


class PaymentProvider(ABC):
    # Enregistré avec chaque paiement, pour savoir à qui appartient sa référence.
    name: str

    @abstractmethod
    def authorize(self, request: PaymentRequest) -> PaymentResult:
        """Demande le paiement. Un refus, un timeout ou une panne se rend en résultat, pas en exception."""

    @abstractmethod
    def cancel(self, request: PaymentRequest) -> bool:
        """
        Annule une demande sans réponse sûre, pour qu'elle ne puisse plus débiter le client.

        Rend False si l'annulation n'est pas certaine. Lève `AlreadyPaidError` si le client a déjà été débité.
        Annuler deux fois est sans effet.
        """
