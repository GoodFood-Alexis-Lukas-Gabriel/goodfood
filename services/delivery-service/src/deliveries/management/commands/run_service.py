import signal
from threading import Event, Thread

import uvicorn
from django.conf import settings
from django.core.asgi import get_asgi_application
from django.core.management.base import BaseCommand
from prometheus_client import start_http_server

from deliveries.messaging.worker import run_messaging

# À l'arrêt, un flux de suivi ne se termine pas seul : il est coupé après ce délai, et le client se reconnecte.
STREAMS_CLOSING_SECONDS = 5


class Command(BaseCommand):
    help = "Lance tout le service : API, flux de suivi, messages, sondes, métriques. S'arrête avec Ctrl+C ou SIGTERM."

    def handle(self, *args, **options):
        stop_requested = Event()
        # Kubernetes envoie SIGTERM : le message en cours est terminé avant l'arrêt.
        for stop_signal in (signal.SIGINT, signal.SIGTERM):
            signal.signal(stop_signal, lambda *_: stop_requested.set())

        # Les deux serveurs tournent dans des threads « daemon » : si la messagerie plante, le processus s'arrête
        # aussi, et Kubernetes le relance.
        start_http_server(settings.METRICS_PORT, settings.BIND_ADDRESS)
        api_config = uvicorn.Config(
            get_asgi_application(),
            host=settings.BIND_ADDRESS,
            port=settings.HTTP_PORT,
            lifespan="off",
            log_config=None,
            access_log=False,
            timeout_graceful_shutdown=STREAMS_CLOSING_SECONDS,
        )
        api_server = uvicorn.Server(api_config)
        # Ouvert ici et non dans le thread : un port déjà pris empêche le service de démarrer.
        api_socket = api_config.bind_socket()
        api_thread = Thread(target=api_server.run, kwargs={"sockets": [api_socket]}, daemon=True)
        api_thread.start()

        run_messaging(stop_requested)

        api_server.should_exit = True
        api_thread.join(STREAMS_CLOSING_SECONDS + 1)
