import uuid
from decimal import Decimal

from django.db import models, transaction
from django.db.models import Q
from django.utils import timezone

from payments.metrics import PAYMENTS
from payments.providers import PaymentOutcome, PaymentRequest, PaymentResult


class PaymentAlreadySettledError(Exception):
    """Le paiement a déjà un statut définitif : un nouveau résultat ne change plus rien."""


class PaymentStatus(models.TextChoices):
    PENDING = "PENDING"
    AUTHORIZED = "AUTHORIZED"
    DECLINED = "DECLINED"
    # Aucune réponse sûre du prestataire après le dernier essai.
    UNAVAILABLE = "UNAVAILABLE"


class Payment(models.Model):
    """
    Paiement d'une commande. Il se crée avec `start` et change de statut avec `record_result` ou `give_up`.

    Seuls une référence technique, un montant et un statut sont gardés, jamais une donnée de carte.
    """

    id = models.UUIDField(primary_key=True, default=uuid.uuid4, editable=False)
    # Unique : une commande n'a qu'un paiement, même si sa demande arrive deux fois en même temps.
    # Pas de clé étrangère : la commande est dans la base d'Order Service.
    order_id = models.UUIDField(unique=True)
    # En euros.
    amount = models.DecimalField(max_digits=10, decimal_places=2)
    status = models.CharField(max_length=20, choices=PaymentStatus, default=PaymentStatus.PENDING)
    provider = models.CharField(max_length=30)
    provider_reference = models.CharField(max_length=255, blank=True)
    failure_reason = models.CharField(max_length=200, blank=True)
    created_at = models.DateTimeField(auto_now_add=True)
    updated_at = models.DateTimeField(auto_now=True)

    class Meta:
        db_table = "payments"
        constraints = [
            models.CheckConstraint(condition=Q(amount__gt=0), name="ck_payments_amount_positive"),
            models.CheckConstraint(condition=Q(status__in=PaymentStatus.values), name="ck_payments_status_known"),
            models.CheckConstraint(
                condition=~Q(status=PaymentStatus.AUTHORIZED) | ~Q(provider_reference=""),
                name="ck_payments_authorized_has_reference",
            ),
            models.CheckConstraint(
                condition=~Q(status__in=[PaymentStatus.DECLINED, PaymentStatus.UNAVAILABLE]) | ~Q(failure_reason=""),
                name="ck_payments_failure_has_reason",
            ),
        ]

    def __str__(self) -> str:
        return f"Paiement {self.id} de la commande {self.order_id} ({self.status})"

    @classmethod
    def start(cls, order_id: uuid.UUID, amount: Decimal, provider_name: str) -> "Payment":
        """
        Enregistre un paiement en attente, avant tout appel au prestataire.

        Lève `ValidationError` si le montant est invalide ou si la commande a déjà un paiement.
        """
        payment = cls(order_id=order_id, amount=amount, provider=provider_name)
        payment.full_clean()
        payment.save(force_insert=True)
        return payment

    def to_request(self) -> PaymentRequest:
        return PaymentRequest(idempotency_key=self.id, order_id=self.order_id, amount=self.amount)

    def record_result(self, result: PaymentResult) -> None:
        """
        Enregistre la réponse du prestataire. Une erreur laisse le paiement en attente : on pourra réessayer.

        Lève `PaymentAlreadySettledError` si le paiement a déjà un statut définitif.
        """
        if result.outcome is PaymentOutcome.ERROR:
            return
        self._settle(PaymentStatus(result.outcome.value), result.provider_reference, result.reason)

    def give_up(self, reason: str) -> None:
        """Clôt le paiement après le dernier essai sans réponse. Mêmes exceptions que `record_result`."""
        self._settle(PaymentStatus.UNAVAILABLE, provider_reference="", failure_reason=reason)

    def _settle(self, status: PaymentStatus, provider_reference: str, failure_reason: str) -> None:
        # Le statut est vérifié et changé dans la même requête SQL : de deux réponses simultanées, une seule passe.
        settled_count = Payment.objects.filter(pk=self.pk, status=PaymentStatus.PENDING).update(
            status=status,
            provider_reference=provider_reference,
            failure_reason=failure_reason,
            updated_at=timezone.now(),
        )
        self.refresh_from_db()
        if settled_count == 0:
            raise PaymentAlreadySettledError(str(self))
        transaction.on_commit(PAYMENTS.labels(self.provider, self.status).inc)


class ProcessedMessage(models.Model):
    """Message déjà traité (inbox) : le revoir ne doit rien relancer."""

    event_id = models.UUIDField(primary_key=True)
    processed_at = models.DateTimeField(auto_now_add=True)

    class Meta:
        db_table = "processed_messages"

    def __str__(self) -> str:
        return str(self.event_id)


class OutboxMessage(models.Model):
    """Réponse à publier, enregistrée avec le statut du paiement : elle survit à une panne de RabbitMQ."""

    # L'eventId du message.
    id = models.UUIDField(primary_key=True)
    routing_key = models.CharField(max_length=100)
    # Le message complet, enveloppe comprise.
    body = models.JSONField()
    created_at = models.DateTimeField(auto_now_add=True)
    published_at = models.DateTimeField(null=True, blank=True)

    class Meta:
        db_table = "outbox_messages"
        indexes = [
            models.Index(
                fields=["created_at"], condition=Q(published_at__isnull=True), name="ix_outbox_messages_pending"
            ),
        ]

    def __str__(self) -> str:
        return f"{self.routing_key} {self.id}"
