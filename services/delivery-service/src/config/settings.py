"""Configuration de Delivery Service, lue dans l'environnement (modèle : env.example)."""

import os

INSTALLED_APPS = ["deliveries"]
MIDDLEWARE = ["deliveries.access.AccessMiddleware", "deliveries.problems.ProblemMiddleware"]
ROOT_URLCONF = "config.urls"

# L'adresse contient un mot de passe : ne jamais l'écrire dans les logs.
MONGODB_URL = os.environ.get("MONGODB_URL", "mongodb://localhost:27017")
MONGODB_DATABASE = os.environ.get("MONGODB_DATABASE", "deliveries")

# URL du realm Keycloak qui émet les jetons. Sans elle, le service refuse de démarrer.
AUTH_AUTHORITY = os.environ.get("AUTH_AUTHORITY", "")
# « false » seulement pour un Keycloak en HTTP sur un réseau local (poste, Minikube).
AUTH_REQUIRE_HTTPS = os.environ.get("AUTH_REQUIRE_HTTPS", "true").lower() != "false"

# Messages de la Saga. L'adresse contient un mot de passe : ne jamais l'écrire dans les logs.
RABBITMQ_URL = os.environ.get("RABBITMQ_URL", "amqp://localhost:5672/")
# Nouveaux essais après une erreur passagère, et délai avant chacun.
RABBITMQ_MAX_RETRIES = int(os.environ.get("RABBITMQ_MAX_RETRIES", "3"))
RABBITMQ_RETRY_DELAY_MS = int(os.environ.get("RABBITMQ_RETRY_DELAY_MS", "5000"))

LOGGING = {
    "version": 1,
    "disable_existing_loggers": False,
    "formatters": {"standard": {"format": "%(asctime)s %(levelname)s %(name)s %(message)s"}},
    "handlers": {"console": {"class": "logging.StreamHandler", "formatter": "standard"}},
    # Bibliothèques : avertissements et erreurs seulement, dont les erreurs 500 de Django.
    "root": {"handlers": ["console"], "level": "WARNING"},
    "loggers": {"deliveries": {"level": "INFO"}},
}

USE_TZ = True
TIME_ZONE = "UTC"
