"""Qui peut appeler quelle route. Tout est refusé par défaut : chaque route déclare `allow_roles` ou `public`."""

import logging
from collections.abc import Callable

from django.conf import settings
from django.core.exceptions import ImproperlyConfigured
from django.http import HttpRequest, HttpResponse

from deliveries.problems import problem
from deliveries.tokens import InvalidTokenError, SigningKeysUnavailableError, TokenVerifier

logger = logging.getLogger(__name__)

CUSTOMER_ROLE = "CUSTOMER"
COURIER_ROLE = "COURIER"
ADMIN_ROLE = "ADMIN"


def allow_roles(*roles: str) -> Callable:
    def declare(view: Callable) -> Callable:
        view.allowed_roles = frozenset(roles)
        return view

    return declare


def public(view: Callable) -> Callable:
    """Ouvre la route à tous, sans jeton. Réservé aux sondes de Kubernetes."""
    view.is_public = True
    return view


class AccessMiddleware:
    """Vérifie le jeton, puis le rôle, avant chaque route. L'utilisateur est ensuite dans `request.identity`."""

    def __init__(self, get_response):
        self.get_response = get_response
        # Au démarrage : une configuration incomplète empêche le service de se lancer.
        self._verifier = TokenVerifier(
            settings.AUTH_AUTHORITY, settings.AUTH_REQUIRE_HTTPS, settings.AUTH_ISSUER
        )

    def __call__(self, request: HttpRequest):
        return self.get_response(request)

    def process_view(self, request: HttpRequest, view: Callable, args, kwargs) -> HttpResponse | None:
        if getattr(view, "is_public", False):
            return None
        try:
            identity = self._verifier.identify(request.headers.get("Authorization", ""))
        except InvalidTokenError:
            refusal = problem(401, "Connexion requise", "INVALID_TOKEN")
            refusal["WWW-Authenticate"] = "Bearer"
            return refusal
        except SigningKeysUnavailableError:
            logger.warning("Keycloak injoignable : aucun jeton ne peut être vérifié")
            return problem(503, "Service momentanément indisponible", "IDENTITY_PROVIDER_UNAVAILABLE")

        if not hasattr(view, "allowed_roles"):
            raise ImproperlyConfigured(f"La route {request.path} ne déclare pas ses rôles avec allow_roles")
        if view.allowed_roles.isdisjoint(identity.roles):
            return problem(403, "Action réservée à un autre rôle", "ROLE_NOT_ALLOWED")
        request.identity = identity
        return None
