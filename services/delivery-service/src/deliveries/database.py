from pymongo import MongoClient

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
