"""Historique des positions GPS dans MongoDB : un document par position, au format GeoJSON."""

from datetime import UTC, datetime
from uuid import UUID

from pymongo import ASCENDING, DESCENDING, GEOSPHERE
from pymongo.database import Database
from pymongo.errors import DuplicateKeyError

from deliveries.metrics import POSITIONS
from deliveries.position import Position


class PositionStore:
    def __init__(self, database: Database):
        self._positions = database["positions"]

    def create_indexes(self) -> None:
        # Sert à trouver la dernière position. Unique : une position renvoyée après une coupure n'est gardée
        # qu'une fois.
        self._positions.create_index([("deliveryId", ASCENDING), ("recordedAt", DESCENDING)], unique=True)
        self._positions.create_index([("location", GEOSPHERE)])

    def add(self, delivery_id: UUID, courier_id: str, position: Position) -> None:
        try:
            self._positions.insert_one(
                {
                    "deliveryId": delivery_id,
                    "courierId": courier_id,
                    # GeoJSON : la longitude d'abord.
                    "location": {"type": "Point", "coordinates": [position.longitude, position.latitude]},
                    "recordedAt": position.recorded_at,
                    "receivedAt": datetime.now(UTC),
                }
            )
        except DuplicateKeyError:
            # Déjà enregistrée : le téléphone n'avait pas reçu notre réponse.
            return
        POSITIONS.inc()

    def latest(self, delivery_id: UUID) -> Position | None:
        """La position relevée le plus tard, même si une plus ancienne est arrivée après elle."""
        document = self._positions.find_one({"deliveryId": delivery_id}, sort=[("recordedAt", DESCENDING)])
        if document is None:
            return None
        longitude, latitude = document["location"]["coordinates"]
        return Position(longitude, latitude, document["recordedAt"])
