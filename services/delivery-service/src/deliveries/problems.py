"""Erreurs de l'API, au format `application/problem+json` comme dans Catalog et Order."""

import logging

from django.http import HttpRequest, JsonResponse
from pymongo.errors import ConnectionFailure

from deliveries.delivery import (
    AlreadyAcceptedError,
    DeliveryNotFoundError,
    InvalidTransitionError,
    NotAssignedCourierError,
    NotOwnOrderError,
)
from deliveries.position import InvalidPositionError

logger = logging.getLogger(__name__)


def problem(status: int, title: str, code: str) -> JsonResponse:
    """`code` permet à l'application mobile de reconnaître l'erreur sans lire le texte."""
    return JsonResponse(
        {"title": title, "status": status, "code": code}, status=status, content_type="application/problem+json"
    )


class ProblemMiddleware:
    """Traduit les refus des missions en réponses HTTP. Une autre erreur suit son cours et donne une 500."""

    def __init__(self, get_response):
        self.get_response = get_response

    def __call__(self, request: HttpRequest):
        return self.get_response(request)

    def process_exception(self, request: HttpRequest, error: Exception) -> JsonResponse | None:
        match error:
            case DeliveryNotFoundError():
                return problem(404, "Mission inconnue", "DELIVERY_NOT_FOUND")
            case NotAssignedCourierError():
                return problem(403, "Cette mission n'est pas la vôtre", "NOT_ASSIGNED_COURIER")
            case NotOwnOrderError():
                return problem(403, "Cette commande n'est pas la vôtre", "NOT_OWN_ORDER")
            case AlreadyAcceptedError():
                return problem(409, "Un autre livreur a déjà pris cette mission", "ALREADY_ACCEPTED")
            case InvalidTransitionError():
                return problem(409, "La mission n'en est pas à cette étape", "INVALID_TRANSITION")
            case InvalidPositionError():
                return problem(400, "Position invalide", "INVALID_POSITION")
            case ConnectionFailure():
                # Le type seulement : le texte de l'erreur contient l'adresse de la base.
                logger.warning("Base injoignable (%s)", type(error).__name__)
                return problem(503, "Service momentanément indisponible", "DATABASE_UNAVAILABLE")
        return None


def not_found(request: HttpRequest, exception: Exception) -> JsonResponse:
    return problem(404, "Page inconnue", "ROUTE_NOT_FOUND")


def server_error(request: HttpRequest) -> JsonResponse:
    return problem(500, "Erreur interne", "INTERNAL_ERROR")
