"""
Pilote un téléphone Android simulé comme une personne : lit ce qui est affiché, appuie, tape.
Il doit être allumé, et seul branché. Tout passe par adb, l'outil d'Android : rien d'autre à installer.
"""

import re
import subprocess
import time
import xml.etree.ElementTree as ET
from pathlib import Path
from typing import NamedTuple

SCREENSHOTS_FOLDER = Path(__file__).resolve().parents[1] / "test-results/phone"
GOODFOOD_PORT = "tcp:8080"

ADB_TIMEOUT_SECONDS = 60
# Large : la machine de GitHub dessine l'écran sans carte graphique.
DISPLAY_TIMEOUT_SECONDS = 40
# Un bouton de course ignore les appuis pendant sa première seconde : l'appli évite ainsi un double appui.
SECONDS_BEFORE_TAP = 1.2
TAB_KEY, ENTER_KEY = "61", "66"


class PhoneError(Exception):
    """Le téléphone n'affiche pas ce que le parcours attend."""


class Element(NamedTuple):
    text: str
    identifier: str
    x: int
    y: int

    def matches(self, pattern: str) -> bool:
        return bool(re.search(pattern, self.text) or re.search(pattern, self.identifier))


def adb(*arguments: str, typed: str = "") -> str:
    answer = subprocess.run(
        ["adb", *arguments], input=typed, capture_output=True, text=True, timeout=ADB_TIMEOUT_SECONDS, check=False
    )
    return answer.stdout


def read_screen() -> list[Element]:
    # Sans le `rm`, une lecture ratée rendrait l'écran d'avant.
    dump = adb("shell", "rm -f /sdcard/screen.xml; uiautomator dump /sdcard/screen.xml >/dev/null 2>&1; cat /sdcard/screen.xml")
    if not dump.startswith("<?xml"):
        return []
    elements = []
    for node in ET.fromstring(dump).iter("node"):
        left, top, right, bottom = map(int, re.findall(r"\d+", node.get("bounds", "")))
        text = node.get("text") or node.get("content-desc") or ""
        elements.append(Element(text, node.get("resource-id", ""), (left + right) // 2, (top + bottom) // 2))
    return elements


def find(pattern: str, seconds: float) -> Element | None:
    """Le premier élément dont le texte ou l'identifiant correspond. `seconds` à 0 : une seule lecture."""
    deadline = time.monotonic() + seconds
    while True:
        for element in read_screen():
            if element.matches(pattern):
                return element
        if time.monotonic() >= deadline:
            return None


def expect(pattern: str, seconds: float = DISPLAY_TIMEOUT_SECONDS) -> Element:
    element = find(pattern, seconds)
    if element is None:
        shown = " | ".join(element.text for element in read_screen() if element.text)
        raise PhoneError(f"« {pattern} » pas affiché après {seconds:.0f} s. À l'écran : {shown or 'aucun texte'}")
    return element


def tap(pattern: str, seconds: float = DISPLAY_TIMEOUT_SECONDS) -> None:
    element = expect(pattern, seconds)
    time.sleep(SECONDS_BEFORE_TAP)
    # L'écran a pu bouger pendant l'attente : un message s'affiche, et le bouton descend.
    element = find(pattern, 0) or element
    adb("shell", "input", "tap", str(element.x), str(element.y))


def press_key(key: str) -> None:
    adb("shell", "input", "keyevent", key)


def type_text(text: str) -> None:
    # Par l'entrée standard : en argument, la liste des programmes du PC montrerait un mot de passe.
    adb("shell", typed=f"input text '{text}'\n")


def take_screenshot(name: str) -> None:
    image = subprocess.run(["adb", "exec-out", "screencap", "-p"], capture_output=True, timeout=ADB_TIMEOUT_SECONDS, check=False).stdout
    SCREENSHOTS_FOLDER.mkdir(parents=True, exist_ok=True)
    (SCREENSHOTS_FOLDER / f"{name}.png").write_bytes(image)


def reach_goodfood() -> None:
    """Le téléphone joint le GoodFood du PC par adb, comme avec le câble."""
    adb("reverse", GOODFOOD_PORT, GOODFOOD_PORT)


def cut_network() -> None:
    """Le téléphone ne joint plus GoodFood. Retirer l'accès au port ne suffit pas : une connexion déjà ouverte resterait."""
    adb("kill-server")
    adb("wait-for-device")
    if GOODFOOD_PORT in adb("reverse", "--list"):
        raise PhoneError("le réseau n'est pas coupé : le téléphone joint encore GoodFood")
