"""Sondes de Kubernetes, sans jeton."""

import logging

from django.db import Error as DjangoDatabaseError
from django.db import connection
from django.http import HttpRequest, HttpResponse

logger = logging.getLogger(__name__)


def live(request: HttpRequest) -> HttpResponse:
    """Le processus répond. Ne dépend ni de la base ni du broker : relancer le service ne les réparerait pas."""
    return HttpResponse("ok", content_type="text/plain")


def ready(request: HttpRequest) -> HttpResponse:
    """La base répond. Le broker n'est pas testé : sans lui, les webhooks fonctionnent et les réponses attendent."""
    try:
        with connection.cursor() as cursor:
            cursor.execute("SELECT 1")
    except DjangoDatabaseError as error:
        logger.warning("Service non prêt : base injoignable (%s)", type(error).__name__)
        return HttpResponse("base injoignable", status=503, content_type="text/plain")
    return HttpResponse("ok", content_type="text/plain")
