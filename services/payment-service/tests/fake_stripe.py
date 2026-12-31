"""Faux serveur Stripe, sans Internet. Il imite ce dont dépend `StripePaymentProvider`, dont le rejeu des clés."""

import json
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from threading import Thread
from urllib.parse import parse_qsl

from payments.stripe_provider import StripePaymentProvider

DECLINED_CARD = "pm_card_visa_chargeDeclinedInsufficientFunds"
EXPIRED_CARD = "pm_card_chargeDeclinedExpiredCard"
# Comme Stripe : une carte expirée est refusée sans `decline_code` (https://docs.stripe.com/testing).
REFUSALS = {
    DECLINED_CARD: {"code": "card_declined", "decline_code": "insufficient_funds"},
    EXPIRED_CARD: {"code": "expired_card"},
}


class FakeStripe:
    def __init__(self):
        self.payment_intents: dict[str, dict] = {}
        # Opérations (« create », « confirm », « retrieve », « cancel ») à faire échouer.
        # Réponse perdue : Stripe a bien traité la demande, mais la connexion se coupe avant sa réponse.
        self.lost_responses: list[str] = []
        # Panne : erreur 500, sans rien traiter.
        self.outages: list[str] = []
        self.response_delay_seconds = 0.0
        self.calls: list[str] = []
        self._responses_by_key: dict[str, tuple[int, dict]] = {}
        self._server = ThreadingHTTPServer(("127.0.0.1", 0), self._request_handler())
        # À la fermeture, attendre les réponses en cours : un thread oublié ferait planter la fin des tests.
        self._server.daemon_threads = False
        self.url = f"http://127.0.0.1:{self._server.server_port}"

    def __enter__(self) -> "FakeStripe":
        Thread(target=self._server.serve_forever, kwargs={"poll_interval": 0.02}).start()
        return self

    def __exit__(self, *_) -> None:
        self._server.shutdown()
        self._server.server_close()

    def respond(self, operation: str, payment_intent_id: str, params: dict, key: str | None) -> tuple[int, dict]:
        """Comme Stripe : une clé déjà vue rend la première réponse, même une erreur 500."""
        if key in self._responses_by_key:
            return self._responses_by_key[key]
        if operation in self.outages:
            self.outages.remove(operation)
            status, content = 500, {"error": {"type": "api_error", "message": "panne simulée"}}
        else:
            status, content = getattr(self, f"_{operation}")(payment_intent_id, params)
        # Copie : la réponse gardée ne suit pas les changements suivants du paiement.
        response = status, json.loads(json.dumps(content))
        if key is not None:
            self._responses_by_key[key] = response
        return response

    def _create(self, _, params: dict) -> tuple[int, dict]:
        if any(name.startswith("payment_method_types") for name in params):
            # Refusé par le vrai Stripe depuis la version d'API 2026-09-30.
            message = "The `payment_method_types` parameter is no longer supported."
            return 400, {"error": {"type": "invalid_request_error", "message": message}}
        payment_intent = {
            "id": f"pi_{len(self.payment_intents) + 1}",
            "object": "payment_intent",
            "status": "requires_confirmation",
            "last_payment_error": None,
            **params,
        }
        self.payment_intents[payment_intent["id"]] = payment_intent
        return 200, payment_intent

    def _retrieve(self, payment_intent_id: str, _) -> tuple[int, dict]:
        return 200, self.payment_intents[payment_intent_id]

    def _confirm(self, payment_intent_id: str, _) -> tuple[int, dict]:
        payment_intent = self.payment_intents[payment_intent_id]
        refusal = REFUSALS.get(payment_intent["payment_method"])
        if refusal is not None:
            card_error = {"type": "card_error", **refusal}
            payment_intent.update(status="requires_payment_method", last_payment_error=card_error)
            return 402, {"error": {**card_error, "payment_intent": payment_intent}}
        payment_intent["status"] = "succeeded"
        return 200, payment_intent

    def _cancel(self, payment_intent_id: str, _) -> tuple[int, dict]:
        payment_intent = self.payment_intents[payment_intent_id]
        if payment_intent["status"] == "succeeded":
            return 400, {"error": {"type": "invalid_request_error", "code": "payment_intent_unexpected_state"}}
        payment_intent["status"] = "canceled"
        return 200, payment_intent

    def _request_handler(fake) -> type[BaseHTTPRequestHandler]:  # noqa: N805 (self est celui de la classe interne)
        class Handler(BaseHTTPRequestHandler):
            def do_GET(self):
                self._answer("retrieve")

            def do_POST(self):
                last_segment = self.path.rsplit("/", 1)[-1]
                self._answer("create" if last_segment == "payment_intents" else last_segment)

            def _answer(self, operation: str):
                params = dict(parse_qsl(self.rfile.read(int(self.headers.get("Content-Length") or 0)).decode()))
                path_segments = self.path.split("/")
                payment_intent_id = path_segments[3] if len(path_segments) > 3 else ""
                fake.calls.append(operation)
                status, content = fake.respond(operation, payment_intent_id, params, self.headers["Idempotency-Key"])
                time.sleep(fake.response_delay_seconds)
                if operation in fake.lost_responses:
                    fake.lost_responses.remove(operation)
                    return
                body = json.dumps(content).encode()
                try:
                    self.send_response(status)
                    self.send_header("Content-Length", str(len(body)))
                    self.end_headers()
                    self.wfile.write(body)
                except ConnectionError:
                    # Le client n'a pas attendu la réponse : c'est le but du test du délai maximal.
                    pass

            def log_message(self, *_):
                pass

        return Handler


def provider_for(fake_stripe: FakeStripe, payment_method: str = "pm_card_visa") -> StripePaymentProvider:
    return StripePaymentProvider("cle-de-test", payment_method, fake_stripe.url)
