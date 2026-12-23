import time
from datetime import UTC, datetime
from uuid import UUID

from django.core.management.base import BaseCommand, CommandError

from deliveries.database import delivery_store, position_store
from deliveries.delivery import DeliveryNotFoundError, DeliveryStatus, InvalidTransitionError
from deliveries.demo_route import point_along_route
from deliveries.position import Position
from deliveries.tracking import record_position

MOVING_STATUSES = {DeliveryStatus.PICKED_UP, DeliveryStatus.IN_TRANSIT}


class Command(BaseCommand):
    help = "Démonstration : fait avancer le livreur d'une commande le long du trajet, sans téléphone."

    def add_arguments(self, parser):
        parser.add_argument("order_id", type=UUID, help="Commande dont le repas a été récupéré")
        parser.add_argument("--duration", type=float, default=120, help="Durée du trajet, en secondes")
        parser.add_argument("--interval", type=float, default=2, help="Délai entre deux positions, en secondes")

    def handle(self, *args, order_id: UUID, duration: float, interval: float, **options):
        if duration <= 0 or interval <= 0:
            raise CommandError("La durée et le délai doivent être positifs.")
        try:
            delivery = delivery_store().get_by_order(order_id)
        except DeliveryNotFoundError as error:
            raise CommandError("Cette commande n'a pas de mission.") from error
        if delivery.status not in MOVING_STATUSES:
            raise CommandError(f"Le livreur n'est pas en route : la mission est au statut {delivery.status}.")

        started_at = time.monotonic()
        progress = 0.0
        while True:
            longitude, latitude = point_along_route(progress)
            position = Position(longitude, latitude, datetime.now(UTC))
            try:
                record_position(delivery_store(), position_store(), delivery.id, delivery.courier_id, position)
            except InvalidTransitionError:
                self.stdout.write("Livraison confirmée : fin de la simulation.")
                return
            if progress == 1:
                self.stdout.write("Destination atteinte. Il reste à confirmer la livraison.")
                return
            time.sleep(interval)
            progress = min(1.0, (time.monotonic() - started_at) / duration)
