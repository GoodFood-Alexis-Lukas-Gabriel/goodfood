import json
import logging
import time
from pathlib import Path
from uuid import uuid4

import pytest
from delivery_requests import create_delivery
from django.core.exceptions import ImproperlyConfigured
from django.test import override_settings
from fake_keycloak import new_private_key
from jsonschema import Draft202012Validator

from config.urls import urlpatterns
from deliveries import health, views
from deliveries.database import mission_database
from deliveries.delivery import DeliveryStatus
from deliveries.tokens import InvalidTokenError, TokenVerifier

COURIER = "courier-1"
OTHER_COURIER = "courier-2"
CONTRACT = json.loads(
    (Path(__file__).parents[3] / "apis/openapi/delivery-service.v1.json").read_text(encoding="utf-8")
)


@pytest.fixture
def as_courier(keycloak):
    return bearer(keycloak.token(COURIER, "COURIER"))


@pytest.fixture
def as_other_courier(keycloak):
    return bearer(keycloak.token(OTHER_COURIER, "COURIER"))


def bearer(token: str) -> dict[str, str]:
    return {"Authorization": f"Bearer {token}"}


def assert_matches_contract(content: dict, schema_name: str) -> None:
    schema = {"$ref": f"#/components/schemas/{schema_name}", "components": CONTRACT["components"]}
    Draft202012Validator(schema).validate(content)


def assert_problem(response, status: int, code: str) -> None:
    assert response.status_code == status
    assert response["Content-Type"] == "application/problem+json"
    assert_matches_contract(response.json(), "Problem")
    assert response.json()["code"] == code


def test_a_courier_carries_a_delivery_from_the_list_to_the_customer(api, store, as_courier):
    delivery = create_delivery(store)

    [offer] = api.get("/deliveries/available", headers=as_courier).json()
    accepted = api.post(f"/deliveries/{offer['id']}/accept", headers=as_courier)
    mine = api.get("/deliveries/mine", headers=as_courier)
    picked_up = api.post(f"/deliveries/{offer['id']}/pickup", headers=as_courier)
    completed = api.post(f"/deliveries/{offer['id']}/complete", headers=as_courier)

    assert offer["id"] == str(delivery.id)
    assert mine.json() == [accepted.json()]
    assert [response.json()["status"] for response in (accepted, picked_up, completed)] == [
        "ACCEPTED",
        "PICKED_UP",
        "DELIVERED",
    ]
    assert api.get("/deliveries/available", headers=as_courier).json() == []
    assert api.get("/deliveries/mine", headers=as_courier).json() == []
    for content in (offer, accepted.json(), completed.json()):
        assert_matches_contract(content, "Delivery")


def test_the_customer_instructions_are_shown_only_after_acceptance(api, store, as_courier):
    delivery = create_delivery(store)

    offers = api.get("/deliveries/available", headers=as_courier)
    accepted = api.post(f"/deliveries/{delivery.id}/accept", headers=as_courier)

    assert "Digicode" not in offers.content.decode()
    assert accepted.json()["deliveryAddress"]["instructions"] == "Digicode 1234"


def test_a_delivery_already_taken_is_refused(api, store, as_courier, as_other_courier):
    delivery = create_delivery(store)
    api.post(f"/deliveries/{delivery.id}/accept", headers=as_courier)

    refusal = api.post(f"/deliveries/{delivery.id}/accept", headers=as_other_courier)

    assert_problem(refusal, 409, "ALREADY_ACCEPTED")


@pytest.mark.parametrize("action", ["pickup", "complete"])
def test_another_courier_cannot_act_on_the_delivery(api, store, as_courier, as_other_courier, action):
    """AUTH-2 de la stratégie de tests."""
    delivery = create_delivery(store)
    api.post(f"/deliveries/{delivery.id}/accept", headers=as_courier)

    refusal = api.post(f"/deliveries/{delivery.id}/{action}", headers=as_other_courier)

    assert_problem(refusal, 403, "NOT_ASSIGNED_COURIER")
    assert store.list_in_progress(COURIER)[0].status is DeliveryStatus.ACCEPTED


def test_a_step_cannot_be_skipped(api, store, as_courier):
    delivery = create_delivery(store)
    api.post(f"/deliveries/{delivery.id}/accept", headers=as_courier)

    assert_problem(api.post(f"/deliveries/{delivery.id}/complete", headers=as_courier), 409, "INVALID_TRANSITION")


def test_an_unknown_delivery_or_route_is_reported(api, as_courier):
    assert_problem(api.post(f"/deliveries/{uuid4()}/accept", headers=as_courier), 404, "DELIVERY_NOT_FOUND")
    assert_problem(api.get("/unknown", headers=as_courier), 404, "ROUTE_NOT_FOUND")


def refused_calls() -> list[tuple[str, str, str | None]]:
    """Chaque route du contrat, sans jeton puis avec chaque rôle qui n'y a pas droit."""
    allowed_roles_by_path = {
        "/deliveries/{deliveryId}/route": {"COURIER", "CUSTOMER", "ADMIN"},
        "/deliveries/by-order/{orderId}": {"CUSTOMER", "ADMIN"},
        "/deliveries/by-order/{orderId}/stream": {"CUSTOMER", "ADMIN"},
    }
    return [
        (method, path, role)
        for path, methods in CONTRACT["paths"].items()
        for method in methods
        for role in (None, "CUSTOMER", "COURIER", "ADMIN")
        if role not in allowed_roles_by_path.get(path, {"COURIER"})
    ]


def test_the_contract_lists_every_route():
    served_paths = {
        "/" + str(route.pattern).replace("<uuid:delivery_id>", "{deliveryId}").replace("<uuid:order_id>", "{orderId}")
        for route in urlpatterns
    }
    probes = {"/health/live", "/health/ready"}

    assert served_paths == set(CONTRACT["paths"]) | probes


def test_only_the_probes_are_public():
    public_views = {route.callback for route in urlpatterns if hasattr(route.callback, "is_public")}

    assert public_views == {health.live, health.ready}


@pytest.mark.parametrize(("method", "path", "role"), refused_calls())
def test_every_route_refuses_the_other_roles(api, keycloak, method, path, role):
    """AUTH-1 et AUTH-2 de la stratégie de tests."""
    headers = {} if role is None else bearer(keycloak.token("someone", role))

    url = path.replace("{deliveryId}", str(uuid4())).replace("{orderId}", str(uuid4()))

    response = getattr(api, method)(url, headers=headers)

    if role is None:
        assert_problem(response, 401, "INVALID_TOKEN")
        assert response["WWW-Authenticate"] == "Bearer"
    else:
        assert_problem(response, 403, "ROLE_NOT_ALLOWED")


@pytest.mark.parametrize(
    "claims",
    [
        {"exp": int(time.time()) - 3600},
        {"exp": None},
        {"sub": None},
        {"iss": "https://autre-emetteur.test/realms/goodfood"},
        {"private_key": new_private_key()},
    ],
    ids=["expiré", "sans expiration", "sans utilisateur", "autre émetteur", "mal signé"],
)
def test_an_invalid_token_is_refused(api, keycloak, claims):
    """AUTH-1 de la stratégie de tests."""
    token = keycloak.token(COURIER, "COURIER", **claims)

    assert_problem(api.get("/deliveries/available", headers=bearer(token)), 401, "INVALID_TOKEN")


def test_the_issuer_can_be_another_address_than_the_one_of_the_keys(keycloak):
    """Dans le cluster, les clés se lisent à l'adresse interne, mais les jetons portent l'adresse publique."""
    public_issuer = "http://localhost:8080/realms/goodfood"
    verifier = TokenVerifier(keycloak.authority, require_https=False, issuer=public_issuer)

    assert verifier.identify(f"Bearer {keycloak.token(COURIER, iss=public_issuer)}").user_id == COURIER
    with pytest.raises(InvalidTokenError):
        verifier.identify(f"Bearer {keycloak.token(COURIER, iss=keycloak.authority)}")


@pytest.mark.parametrize("header", ["Bearer", "Bearer pas-un-jeton", "Basic Y291cmllcg=="])
def test_an_unreadable_authorization_header_is_refused(api, header):
    assert_problem(api.get("/deliveries/available", headers={"Authorization": header}), 401, "INVALID_TOKEN")


@pytest.mark.parametrize("realm_access", [None, "COURIER", {}, {"roles": "COURIER"}, {"roles": [{"name": "COURIER"}]}])
def test_malformed_roles_give_no_access(api, keycloak, realm_access):
    token = keycloak.token(COURIER, realm_access=realm_access)

    assert_problem(api.get("/deliveries/available", headers=bearer(token)), 403, "ROLE_NOT_ALLOWED")


def test_a_route_without_declared_roles_answers_nobody(api, as_courier, monkeypatch):
    monkeypatch.delattr(views.list_available, "allowed_roles")

    assert_problem(api.get("/deliveries/available", headers=as_courier), 500, "INTERNAL_ERROR")


def test_nobody_gets_in_when_keycloak_cannot_be_reached(api, as_courier, keycloak):
    keycloak.stop()

    assert_problem(api.get("/deliveries/available", headers=as_courier), 503, "IDENTITY_PROVIDER_UNAVAILABLE")


def test_a_database_failure_is_reported_without_its_address(api, as_courier, caplog):
    unreachable_url = "mongodb://delivery:mot-de-passe-secret@127.0.0.1:1"
    with override_settings(MONGODB_URL=unreachable_url), caplog.at_level(logging.DEBUG, logger="deliveries"):
        mission_database.cache_clear()
        response = api.get("/deliveries/available", headers=as_courier)

    assert_problem(response, 503, "DATABASE_UNAVAILABLE")
    assert "mot-de-passe-secret" not in caplog.text


def test_tokens_are_never_logged(api, keycloak, caplog):
    """AUTH-4 de la stratégie de tests."""
    tokens = [keycloak.token(COURIER, "COURIER"), keycloak.token("someone", "CUSTOMER"), keycloak.token(COURIER, exp=1)]

    with caplog.at_level(logging.DEBUG):
        statuses = [api.get("/deliveries/available", headers=bearer(token)).status_code for token in tokens]

    assert statuses == [200, 403, 401]
    # Le test ne prouve rien si aucun log n'est capté.
    assert caplog.records
    for token in tokens:
        assert token not in caplog.text


@pytest.mark.parametrize("authority", ["", "http://keycloak.test/realms/goodfood"])
def test_the_service_does_not_start_without_a_safe_issuer(authority):
    with pytest.raises(ImproperlyConfigured):
        TokenVerifier(authority, require_https=True)
