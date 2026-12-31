"""
Joue le livreur dans l'appli installée sur un téléphone simulé : deux courses, dont une sans réseau.

Lancé par tests/end-to-end/run-courier-app.sh, qui passe les commandes et contrôle ensuite qu'elles sont livrées. Il donne :
    DEMO_PASSWORD             mot de passe du compte demo-livreur
    STREET                    adresse de la première course
    STREET_WITHOUT_NETWORK    adresse de la seconde
"""

import os
import re
import subprocess
import sys
from pathlib import Path

from simulated_phone import (
    ENTER_KEY,
    TAB_KEY,
    PhoneError,
    adb,
    cut_network,
    expect,
    press_key,
    reach_goodfood,
    take_screenshot,
    tap,
    type_text,
)

APP = "fr.goodfood.courier"
COURIER_ACCOUNT = "demo-livreur"
MOVE_PHONE = Path(__file__).resolve().parents[1] / "scripts/move_phone.py"

MISSIONS_LIST = "^(À prendre|En cours)"
# Des identifiants, et pas des textes : la page de Keycloak et la question d'Android suivent la langue du téléphone.
KEYCLOAK_USERNAME = "^username$"
ALLOW_POSITION = "permission_allow_foreground_only_button"
# Les questions de Chrome, la toute première fois qu'il s'ouvre. Seulement en anglais, la langue d'un téléphone simulé neuf.
CHROME_WELCOME = "^(Use without an account|Stay signed out|No thanks|Accept & continue|Got it)$"
CHROME_WELCOME_SCREENS_MAX = 4

# Un jeton, ou le code qui en donne un.
SECRET_IN_LOG = r"eyJ|[?&]code="


def done(step: str) -> None:
    print(f"ok     {step}", flush=True)


def move_phone(seconds: int) -> None:
    subprocess.run([sys.executable, MOVE_PHONE, "--seconds", str(seconds)], check=True)


def start_app() -> None:
    adb("shell", "am", "start", "-W", "-n", f"{APP}/.MainActivity")


def stop_app() -> None:
    """Comme « Forcer l'arrêt » dans les réglages d'Android : l'appli n'est pas prévenue."""
    adb("shell", "am", "force-stop", APP)


def sign_in() -> None:
    tap("^Se connecter$")
    for _ in range(CHROME_WELCOME_SCREENS_MAX + 1):
        shown = expect(f"{MISSIONS_LIST}|{KEYCLOAK_USERNAME}|{CHROME_WELCOME}")
        if not shown.matches(CHROME_WELCOME):
            break
        tap(CHROME_WELCOME)
    # La session de Keycloak dure plus longtemps que l'appli : il ne redemande pas toujours le mot de passe.
    if shown.matches(KEYCLOAK_USERNAME):
        tap(KEYCLOAK_USERNAME)
        type_text(COURIER_ACCOUNT)
        press_key(TAB_KEY)
        type_text(os.environ["DEMO_PASSWORD"])
        press_key(ENTER_KEY)
    expect(MISSIONS_LIST)


def accept_mission(street: str) -> None:
    tap(re.escape(street))
    tap("^Accepter la course$")
    # Android ne demande la position qu'à la première course.
    shown = expect(f"{ALLOW_POSITION}|^Allez au restaurant$")
    if shown.matches(ALLOW_POSITION):
        tap(ALLOW_POSITION)
    expect("^Allez au restaurant$")


def deliver(street: str) -> None:
    accept_mission(street)
    move_phone(seconds=2)
    expect("^Position envoyée$")
    done("course acceptée, position du téléphone reçue par GoodFood")
    tap("^Commande récupérée$")
    expect("^Livrez la commande$")
    move_phone(seconds=10)
    tap("^Commande livrée$")
    expect("^Course terminée$")
    done("repas récupéré, puis remis au client")
    tap("^Voir les courses$")


def deliver_without_network(street: str) -> None:
    accept_mission(street)
    cut_network()
    tap("^Commande récupérée$")
    expect("^Livrez la commande$")
    expect("^Pas de réseau. La récupération est notée")
    tap("^Commande livrée$")
    expect("^Livraison en attente d’envoi$")
    done("sans réseau : les deux étapes sont notées dans le téléphone")
    stop_app()
    start_app()
    expect("^Se connecter$")
    reach_goodfood()
    sign_in()
    done("appli arrêtée puis rouverte, réseau revenu, livreur reconnecté")


def check_phone_log() -> None:
    """Android garde un journal que d'autres outils lisent : aucun jeton ne doit s'y trouver."""
    lines = adb("logcat", "-d").splitlines()
    leaks = [line for line in lines if re.search(SECRET_IN_LOG, line)]
    if not lines or leaks:
        # Les lignes elles-mêmes ne s'affichent pas : le journal de la CD est public.
        raise PhoneError(f"journal du téléphone : {len(leaks)} lignes avec un jeton ou un code de connexion, sur {len(lines)}")
    done(f"ni jeton ni code de connexion dans le journal du téléphone ({len(lines)} lignes)")


def play() -> None:
    adb("logcat", "-c")
    # Repartir d'une appli neuve : ni autorisation déjà donnée, ni étape gardée d'un essai coupé.
    adb("shell", "pm", "clear", APP)
    reach_goodfood()
    start_app()
    sign_in()
    done("connexion par la page de Keycloak, puis retour dans l'appli")
    deliver(os.environ["STREET"])
    deliver_without_network(os.environ["STREET_WITHOUT_NETWORK"])
    check_phone_log()


if __name__ == "__main__":
    try:
        play()
    except (PhoneError, subprocess.SubprocessError) as error:
        take_screenshot("failure")
        print(f"ÉCHEC  {error}", file=sys.stderr)
        sys.exit(1)
