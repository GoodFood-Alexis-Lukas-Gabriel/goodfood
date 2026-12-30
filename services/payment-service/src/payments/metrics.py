"""Métriques au format Prometheus. Mêmes noms que ceux d'Order Service pour les messages."""

from prometheus_client import Counter, Histogram

PAYMENTS = Counter("goodfood_payments", "Paiements clos, par statut", ["provider", "status"])
PROVIDER_DURATION = Histogram(
    "goodfood_payment_provider_duration_seconds",
    "Durée d'une demande au prestataire, par réponse",
    ["provider", "outcome"],
    # Jusqu'à 30 s : une demande à Stripe fait au plus 4 appels de 7 s (stripe_provider.py).
    buckets=(0.05, 0.1, 0.25, 0.5, 1, 2.5, 5, 10, 20, 30),
)
MESSAGES_HANDLED = Counter(
    "goodfood_messages_handled", "Messages reçus : applied, already_done, retried, dead_lettered", ["outcome"]
)
MESSAGES_PUBLISHED = Counter("goodfood_messages_published", "Messages publiés par l'outbox", ["event_type"])
