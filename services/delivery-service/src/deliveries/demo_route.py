"""
Trajet de démonstration, le même pour toutes les livraisons (décision D-05 du livret Scrum) : à Lille, de la place de la
Gare à la rue des Stations. Provenance des points : docs/recherches/demo-route.md.
"""

from itertools import pairwise
from math import cos, hypot, radians

# Mention demandée par la licence des données, à afficher avec le trajet.
ATTRIBUTION = "© les contributeurs d'OpenStreetMap"

# (longitude, latitude), du départ à la destination.
ROUTE = [
    (3.069473, 50.636639),
    (3.069717, 50.636884),
    (3.07139, 50.637595),
    (3.070143, 50.639092),
    (3.068697, 50.638414),
    (3.067385, 50.637615),
    (3.065687, 50.637421),
    (3.065519, 50.637478),
    (3.065211, 50.637147),
    (3.06423, 50.636715),
    (3.06394, 50.636742),
    (3.06339, 50.637234),
    (3.063104, 50.637267),
    (3.056683, 50.634534),
    (3.059276, 50.633087),
    (3.054604, 50.630055),
    (3.053438, 50.629745),
    (3.052211, 50.630963),
    (3.053266, 50.631418),
]


def point_along_route(progress: float) -> tuple[float, float]:
    """Le point atteint à cette part du trajet, de 0 (départ) à 1 (destination), à vitesse constante."""
    segments = list(pairwise(ROUTE))
    lengths = [distance(start, end) for start, end in segments]
    remaining = progress * sum(lengths)
    for (start, end), length in zip(segments, lengths, strict=True):
        if remaining <= length:
            share = remaining / length
            return start[0] + share * (end[0] - start[0]), start[1] + share * (end[1] - start[1])
        remaining -= length
    return ROUTE[-1]


def distance(start: tuple[float, float], end: tuple[float, float]) -> float:
    """Distance en degrés de latitude, assez juste à l'échelle d'une ville."""
    # À Lille, un degré de longitude est plus court qu'un degré de latitude.
    longitude_scale = cos(radians(start[1]))
    return hypot((end[0] - start[0]) * longitude_scale, end[1] - start[1])
