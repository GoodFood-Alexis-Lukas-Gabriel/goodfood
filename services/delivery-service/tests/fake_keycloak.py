"""Faux Keycloak : signe des jetons et sert sa clé publique en HTTP, comme le vrai."""

import json
import time
from http.server import BaseHTTPRequestHandler, HTTPServer
from threading import Thread

import jwt
from cryptography.hazmat.primitives.asymmetric import rsa
from jwt.algorithms import RSAAlgorithm

KEY_ID = "test-key"


def new_private_key() -> rsa.RSAPrivateKey:
    return rsa.generate_private_key(public_exponent=65537, key_size=2048)


class FakeKeycloak:
    def __init__(self):
        self.private_key = new_private_key()
        public_key = RSAAlgorithm.to_jwk(self.private_key.public_key(), as_dict=True)
        key_set = json.dumps({"keys": [{**public_key, "kid": KEY_ID, "use": "sig", "alg": "RS256"}]}).encode()

        class Handler(BaseHTTPRequestHandler):
            def do_GET(self):  # noqa: N802 - nom imposé par http.server
                self.send_response(200 if self.path == "/realms/goodfood/protocol/openid-connect/certs" else 404)
                self.end_headers()
                self.wfile.write(key_set)

            def log_message(self, *args):
                """Pas de trace dans la sortie des tests."""

        self._server = HTTPServer(("127.0.0.1", 0), Handler)
        self.authority = f"http://127.0.0.1:{self._server.server_port}/realms/goodfood"

    def __enter__(self) -> "FakeKeycloak":
        Thread(target=self._server.serve_forever, kwargs={"poll_interval": 0.01}, daemon=True).start()
        return self

    def __exit__(self, *_):
        self.stop()

    def stop(self) -> None:
        self._server.shutdown()
        self._server.server_close()

    def token(self, user_id: str, *roles: str, private_key: rsa.RSAPrivateKey | None = None, **claims) -> str:
        """Jeton valable 5 minutes. `claims` remplace ou ajoute des claims ; None en retire un."""
        now = int(time.time())
        content = {
            "iss": self.authority,
            "sub": user_id,
            "iat": now,
            "exp": now + 300,
            "realm_access": {"roles": list(roles)},
            **claims,
        }
        present_claims = {name: value for name, value in content.items() if value is not None}
        return jwt.encode(
            present_claims, private_key or self.private_key, algorithm="RS256", headers={"kid": KEY_ID}
        )
