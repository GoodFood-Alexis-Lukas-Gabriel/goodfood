"""Le contrat REST de Payment, écrit à la main : les tests le comparent à ce que le service fait."""

import json
from pathlib import Path

CONTRACT_FILE = Path(__file__).parents[3] / "apis" / "openapi" / "payment-service.v1.json"
DOCUMENTED_PATHS = json.loads(CONTRACT_FILE.read_text(encoding="utf-8"))["paths"]

WEBHOOK_PATH = "/webhooks/stripe"
WEBHOOK_CONTRACT = DOCUMENTED_PATHS[WEBHOOK_PATH]["post"]
[SIGNATURE_HEADER] = [parameter["name"] for parameter in WEBHOOK_CONTRACT["parameters"]]
