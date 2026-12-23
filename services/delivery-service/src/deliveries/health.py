"""Sondes de Kubernetes, sans jeton."""

import logging

from django.http import HttpRequest, HttpResponse
from pymongo.errors import PyMongoError

from deliveries.access import public
from deliveries.database import mission_database

logger = logging.getLogger(__name__)


@public
def live(request: HttpRequest) -> HttpResponse:
    """Le processus répond. Ne dépend ni de la base ni du broker : relancer le service ne les réparerait pas."""
    return HttpResponse("ok", content_type="text/plain")


@public
def ready(request: HttpRequest) -> HttpResponse:
    """
    La base répond. Ni le broker ni Keycloak ne sont testés : sans broker, l'API fonctionne et les événements
    attendent ; sans Keycloak, les clés déjà lues servent encore quelques minutes.
    """
    try:
        mission_database().command("ping")
    except PyMongoError as error:
        logger.warning("Service non prêt : base injoignable (%s)", type(error).__name__)
        return HttpResponse("base injoignable", status=503, content_type="text/plain")
    return HttpResponse("ok", content_type="text/plain")
