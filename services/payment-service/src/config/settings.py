"""Configuration de Payment Service, lue dans l'environnement (modèle : env.example)."""

import os

INSTALLED_APPS = ["payments"]
ROOT_URLCONF = "config.urls"
# Noms par lesquels le service est appelé, séparés par des virgules.
ALLOWED_HOSTS = os.environ.get("ALLOWED_HOSTS", "localhost,127.0.0.1").split(",")

DATABASES = {
    "default": {
        "ENGINE": "django.db.backends.postgresql",
        "HOST": os.environ.get("DATABASE_HOST", "localhost"),
        "PORT": os.environ.get("DATABASE_PORT", "5432"),
        "NAME": os.environ.get("DATABASE_NAME", "payments"),
        "USER": os.environ.get("DATABASE_USER", "payments"),
        "PASSWORD": os.environ.get("DATABASE_PASSWORD", ""),
        # En secondes : garder la connexion ouverte entre deux messages.
        "CONN_MAX_AGE": 60,
    }
}

# Les noms possibles sont dans payments/provider_selection.py.
PAYMENT_PROVIDER = os.environ.get("PAYMENT_PROVIDER", "mock")
# Clé secrète d'un sandbox Stripe : ne jamais l'écrire dans les logs.
STRIPE_API_KEY = os.environ.get("STRIPE_API_KEY", "")
# Carte de test utilisée pour tous les paiements : la demande de la Saga n'en transmet pas.
STRIPE_PAYMENT_METHOD = os.environ.get("STRIPE_PAYMENT_METHOD", "pm_card_visa")
# Secret qui prouve qu'un webhook vient de Stripe. Sans lui, tous les webhooks sont refusés.
STRIPE_WEBHOOK_SECRET = os.environ.get("STRIPE_WEBHOOK_SECRET", "")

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
    "loggers": {"payments": {"handlers": ["console"], "level": "INFO"}},
}

USE_TZ = True
TIME_ZONE = "UTC"
