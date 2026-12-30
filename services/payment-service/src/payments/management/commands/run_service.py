import signal
from threading import Event, Thread

import waitress
from django.conf import settings
from django.core.management.base import BaseCommand
from django.core.wsgi import get_wsgi_application
from prometheus_client import start_http_server

from payments.messaging.worker import run_messaging
from payments.provider_selection import configured_payment_provider

# Un webhook Stripe est bien plus petit. La route est publique : ne pas laisser un inconnu remplir le disque.
MAX_REQUEST_BODY_BYTES = 1_000_000


class Command(BaseCommand):
    help = "Lance le service : messages de la Saga, webhooks, sondes et métriques. S'arrête avec Ctrl+C ou SIGTERM."

    def handle(self, *args, **options):
        provider = configured_payment_provider()
        stop_requested = Event()
        # Kubernetes envoie SIGTERM : le message en cours est terminé avant l'arrêt.
        for stop_signal in (signal.SIGINT, signal.SIGTERM):
            signal.signal(stop_signal, lambda *_: stop_requested.set())

        # Les deux serveurs tournent dans des threads « daemon » : si la messagerie plante, le processus s'arrête
        # aussi, et Kubernetes le relance.
        start_http_server(settings.METRICS_PORT, settings.BIND_ADDRESS)
        api_server = waitress.create_server(
            get_wsgi_application(),
            host=settings.BIND_ADDRESS,
            port=settings.HTTP_PORT,
            max_request_body_size=MAX_REQUEST_BODY_BYTES,
        )
        Thread(target=api_server.run, daemon=True).start()

        run_messaging(provider, stop_requested)
