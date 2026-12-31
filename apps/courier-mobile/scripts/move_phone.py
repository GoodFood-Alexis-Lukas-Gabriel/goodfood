"""
Fait suivre au téléphone simulé le trajet de démonstration, à Lille : l'appli lit ces positions comme celles d'un vrai GPS.
Le trajet vient de Delivery (demo_route.py). Ne marche pas avec un vrai téléphone : lui donne sa vraie position.

    python3 scripts/move_phone.py --seconds 120
"""

import argparse
import subprocess
import sys
import time
from pathlib import Path

REPOSITORY = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(REPOSITORY / "services/delivery-service/src/deliveries"))

from demo_route import point_along_route  # noqa: E402 (le chemin vers Delivery doit être connu avant)

SECONDS_BETWEEN_POINTS = 1


def move_phone(seconds: int) -> None:
    for elapsed in range(0, seconds + 1, SECONDS_BETWEEN_POINTS):
        longitude, latitude = point_along_route(elapsed / seconds)
        # « emu » ne parle qu'à un téléphone simulé.
        subprocess.run(["adb", "emu", "geo", "fix", f"{longitude:.6f}", f"{latitude:.6f}"], check=True, stdout=subprocess.DEVNULL)
        time.sleep(SECONDS_BETWEEN_POINTS)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description="Fait suivre le trajet de Lille au téléphone simulé.")
    parser.add_argument("--seconds", type=int, default=120, help="durée du trajet (120 par défaut)")
    move_phone(parser.parse_args().seconds)
