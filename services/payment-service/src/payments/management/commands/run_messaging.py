import signal
from threading import Event

from django.core.management.base import BaseCommand

from payments.messaging.worker import run_messaging
from payments.provider_selection import configured_payment_provider


class Command(BaseCommand):
    help = "Traite les demandes de paiement de la Saga et publie les réponses, jusqu'à Ctrl+C ou SIGTERM."

    def handle(self, *args, **options):
        stop_requested = Event()
        # Kubernetes envoie SIGTERM : le message en cours est terminé avant l'arrêt.
        for stop_signal in (signal.SIGINT, signal.SIGTERM):
            signal.signal(stop_signal, lambda *_: stop_requested.set())

        run_messaging(configured_payment_provider(), stop_requested)
