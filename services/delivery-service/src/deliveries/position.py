"""Position GPS envoyée par le livreur."""

import json
from dataclasses import dataclass
from datetime import UTC, datetime, timedelta

# Écart toléré entre l'horloge du téléphone et la nôtre. Sans cette limite, une position datée de demain resterait
# « la dernière » jusqu'à demain.
MAX_CLOCK_ADVANCE = timedelta(minutes=1)


class InvalidPositionError(Exception):
    """Position illisible, hors du globe ou datée du futur."""


@dataclass(frozen=True)
class Position:
    longitude: float
    latitude: float
    # Heure du relevé par le téléphone, pas celle de la réception.
    recorded_at: datetime


def read_position(body: bytes) -> Position:
    """Lit la position envoyée par l'application mobile. Lève `InvalidPositionError` si elle n'est pas valide."""
    try:
        content = json.loads(body)
        longitude, latitude = content["longitude"], content["latitude"]
        recorded_at = datetime.fromisoformat(content["recordedAt"])
    except (ValueError, KeyError, TypeError, RecursionError) as error:
        raise InvalidPositionError from error

    is_on_the_globe = is_number_within(longitude, 180) and is_number_within(latitude, 90)
    # Sans fuseau, on ne sait pas de quel instant il s'agit.
    has_timezone = recorded_at.tzinfo is not None
    if not is_on_the_globe or not has_timezone or recorded_at > datetime.now(UTC) + MAX_CLOCK_ADVANCE:
        raise InvalidPositionError
    return Position(longitude, latitude, recorded_at)


def is_number_within(value: object, limit: int) -> bool:
    # type() et non isinstance() : pour Python, True est aussi un entier.
    return type(value) in (int, float) and -limit <= value <= limit
