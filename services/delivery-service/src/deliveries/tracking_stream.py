"""Flux de suivi au format SSE (Server-Sent Events) : une connexion HTTP qui reste ouverte."""

import asyncio
import json
import logging
import time
from collections.abc import AsyncIterator, Callable

from pymongo.errors import PyMongoError

from deliveries.delivery import DeliveryStatus
from deliveries.metrics import TRACKING_STREAMS

logger = logging.getLogger(__name__)

# Délai entre deux lectures de la base. Chaque pod lit la même base : aucun échange entre pods n'est nécessaire.
READ_INTERVAL_SECONDS = 2
# Sans nouveauté, un commentaire évite qu'un intermédiaire ferme une connexion qui paraît inutilisée.
KEEP_ALIVE_SECONDS = 15


async def stream_tracking(read_tracking: Callable[[], dict], token_expires_at: float) -> AsyncIterator[str]:
    """Le flux de suivi, compté dans les métriques tant qu'il est ouvert."""
    with TRACKING_STREAMS.track_inprogress():
        async for event in tracking_events(read_tracking, token_expires_at):
            yield event


async def tracking_events(read_tracking: Callable[[], dict], token_expires_at: float) -> AsyncIterator[str]:
    """
    Envoie le suivi à la connexion, puis à chaque changement. Se termine quand la commande est livrée, quand le jeton
    expire ou quand la base ne répond plus : le client se reconnecte alors, et reçoit d'abord l'état actuel.
    """
    last_tracking = None
    last_sent_at = time.monotonic()
    while time.time() < token_expires_at:
        try:
            # Dans un thread : la lecture de MongoDB ne bloque pas les autres connexions.
            tracking = await asyncio.to_thread(read_tracking)
        except PyMongoError as error:
            # Le type seulement : le texte de l'erreur peut contenir l'adresse de la base.
            logger.warning("Flux de suivi interrompu : base injoignable (%s)", type(error).__name__)
            return

        if tracking != last_tracking:
            yield f"event: tracking\ndata: {json.dumps(tracking)}\n\n"
            last_tracking, last_sent_at = tracking, time.monotonic()
        elif time.monotonic() - last_sent_at >= KEEP_ALIVE_SECONDS:
            yield ": keep-alive\n\n"
            last_sent_at = time.monotonic()

        if tracking["status"] == DeliveryStatus.DELIVERED:
            return
        seconds_before_expiry = max(0, token_expires_at - time.time())
        await asyncio.sleep(min(READ_INTERVAL_SECONDS, seconds_before_expiry))
