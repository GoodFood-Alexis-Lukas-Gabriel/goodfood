from functools import cache

from django.conf import settings
from pymongo import MongoClient

from deliveries.delivery_store import DeliveryStore

# Sans limite courte, une base muette bloquerait chaque requête 30 s (valeur par défaut de PyMongo).
SERVER_SELECTION_TIMEOUT_MS = 3000


def connect(url: str) -> MongoClient:
    """Ouvre la connexion à MongoDB. L'adresse contient un mot de passe : ne jamais l'écrire dans les logs."""
    return MongoClient(
        url,
        # Les dates relues portent leur fuseau (UTC), comme celles qu'on enregistre.
        tz_aware=True,
        uuidRepresentation="standard",
        serverSelectionTimeoutMS=SERVER_SELECTION_TIMEOUT_MS,
    )


@cache
def delivery_store() -> DeliveryStore:
    """Les missions de la base configurée. Une seule connexion pour tout le service, partagée entre les threads."""
    store = DeliveryStore(connect(settings.MONGODB_URL)[settings.MONGODB_DATABASE])
    # Avant toute écriture : sans l'index unique, une commande pourrait avoir deux missions.
    # Si MongoDB ne répond pas, l'erreur remonte et l'appel suivant réessaie.
    store.create_indexes()
    return store
