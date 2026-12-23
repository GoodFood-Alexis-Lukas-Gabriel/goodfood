import signal
from threading import Event

from django.core.management.base import BaseCommand

from deliveries.messaging.worker import run_messaging


class Command(BaseCommand):
    help = "Lit les demandes de la Saga et publie les événements. S'arrête avec Ctrl+C ou SIGTERM."

    def handle(self, *args, **options):
        stop_requested = Event()
        # Kubernetes envoie SIGTERM : le message en cours est terminé avant l'arrêt.
        for stop_signal in (signal.SIGINT, signal.SIGTERM):
            signal.signal(stop_signal, lambda *_: stop_requested.set())
        run_messaging(stop_requested)
