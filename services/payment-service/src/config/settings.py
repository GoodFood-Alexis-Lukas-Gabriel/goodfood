"""Configuration de Payment Service, lue dans l'environnement (modèle : env.example)."""

import os

INSTALLED_APPS = ["payments"]

DATABASES = {
    "default": {
        "ENGINE": "django.db.backends.postgresql",
        "HOST": os.environ.get("DATABASE_HOST", "localhost"),
        "PORT": os.environ.get("DATABASE_PORT", "5432"),
        "NAME": os.environ.get("DATABASE_NAME", "payments"),
        "USER": os.environ.get("DATABASE_USER", "payments"),
        "PASSWORD": os.environ.get("DATABASE_PASSWORD", ""),
    }
}

# Les noms possibles sont dans payments/provider_selection.py.
PAYMENT_PROVIDER = os.environ.get("PAYMENT_PROVIDER", "mock")

USE_TZ = True
TIME_ZONE = "UTC"
