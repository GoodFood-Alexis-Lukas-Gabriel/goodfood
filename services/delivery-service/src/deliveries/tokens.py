"""
Vérification des JWT émis par Keycloak. La gateway les valide déjà ; le service les valide à nouveau pour ne pas
dépendre d'elle seule.
"""

from dataclasses import dataclass

import jwt
from django.core.exceptions import ImproperlyConfigured

# Seul algorithme accepté : le jeton ne choisit pas lui-même comment il est vérifié.
SIGNING_ALGORITHM = "RS256"
# Écart toléré entre l'horloge de Keycloak et la nôtre.
CLOCK_SKEW_SECONDS = 30
KEYCLOAK_TIMEOUT_SECONDS = 5


class InvalidTokenError(Exception):
    """Jeton absent, expiré, mal signé ou d'un autre émetteur."""


class SigningKeysUnavailableError(Exception):
    """Keycloak ne répond pas : impossible de vérifier le jeton."""


@dataclass(frozen=True)
class Identity:
    # Identifiant Keycloak de l'utilisateur (claim « sub »).
    user_id: str
    roles: frozenset[str]
    # En secondes depuis 1970 (claim « exp »).
    token_expires_at: float


class TokenVerifier:
    def __init__(self, authority: str, require_https: bool, issuer: str = ""):
        """`authority` sert à lire les clés ; `issuer` est l'émetteur attendu, la même adresse par défaut."""
        if not authority:
            raise ImproperlyConfigured("Définir AUTH_AUTHORITY, l'URL du realm Keycloak (voir env.example).")
        if require_https and not authority.lower().startswith("https://"):
            raise ImproperlyConfigured(
                "AUTH_AUTHORITY n'est pas en HTTPS. Pour un Keycloak en HTTP sur un réseau local, "
                "définir explicitement AUTH_REQUIRE_HTTPS=false."
            )
        self._issuer = (issuer or authority).rstrip("/")
        # Garde les clés en mémoire : Keycloak n'est pas appelé à chaque requête.
        self._signing_keys = jwt.PyJWKClient(
            f"{authority.rstrip('/')}/protocol/openid-connect/certs", timeout=KEYCLOAK_TIMEOUT_SECONDS
        )

    def identify(self, authorization_header: str) -> Identity:
        scheme, _, token = authorization_header.partition(" ")
        if scheme.lower() != "bearer":
            raise InvalidTokenError
        try:
            claims = jwt.decode(
                token,
                self._signing_keys.get_signing_key_from_jwt(token),
                algorithms=[SIGNING_ALGORITHM],
                issuer=self._issuer,
                leeway=CLOCK_SKEW_SECONDS,
                # Audience non vérifiée pour l'instant, comme Catalog et Order : limite DL-10 du livret Scrum.
                options={"require": ["exp", "iss", "sub"], "verify_aud": False},
            )
        except jwt.PyJWKClientConnectionError as error:
            raise SigningKeysUnavailableError from error
        except jwt.PyJWTError as error:
            raise InvalidTokenError from error
        return Identity(user_id=claims["sub"], roles=realm_roles(claims), token_expires_at=float(claims["exp"]))


def realm_roles(claims: dict) -> frozenset[str]:
    """Rôles du claim `realm_access.roles`. Un claim absent ou mal formé ne donne aucun rôle."""
    realm_access = claims.get("realm_access")
    roles = realm_access.get("roles") if isinstance(realm_access, dict) else None
    if not isinstance(roles, list):
        return frozenset()
    return frozenset(role for role in roles if isinstance(role, str))
