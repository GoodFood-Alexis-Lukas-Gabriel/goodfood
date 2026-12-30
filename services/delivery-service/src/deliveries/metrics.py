"""Métriques au format Prometheus. Mêmes noms que ceux d'Order et de Payment pour les messages."""

from prometheus_client import Counter, Gauge

DELIVERIES = Counter("goodfood_deliveries", "Missions arrivées à chaque statut", ["status"])
POSITIONS = Counter("goodfood_positions", "Positions GPS enregistrées")
TRACKING_STREAMS = Gauge("goodfood_tracking_streams", "Flux de suivi ouverts en ce moment")
MESSAGES_HANDLED = Counter(
    "goodfood_messages_handled",
    "Messages reçus : applied, already_done, retried, failed (réponse DeliveryFailed), dead_lettered",
    ["outcome"],
)
MESSAGES_PUBLISHED = Counter("goodfood_messages_published", "Messages publiés sur RabbitMQ", ["event_type"])
