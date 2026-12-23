import os
from uuid import uuid4

import django
import pytest
from django.test import Client, override_settings
from fake_keycloak import FakeKeycloak
from testcontainers.community.mongodb import MongoDbContainer

from deliveries.database import connect, delivery_store
from deliveries.delivery_store import DeliveryStore

os.environ.setdefault("DJANGO_SETTINGS_MODULE", "config.settings")
django.setup()

MONGODB_IMAGE = "mongo:8.0"


@pytest.fixture(scope="session")
def mongodb_url():
    """Vrai MongoDB : celui de MONGODB_URL s'il est donné, sinon un conteneur jetable."""
    if "MONGODB_URL" in os.environ:
        yield os.environ["MONGODB_URL"]
        return

    with MongoDbContainer(MONGODB_IMAGE) as mongodb:
        yield mongodb.get_connection_url()


@pytest.fixture
def database(mongodb_url):
    """Une base neuve pour chaque test, supprimée ensuite."""
    with connect(mongodb_url) as client:
        name = f"test_deliveries_{uuid4().hex}"
        yield client[name]
        client.drop_database(name)


@pytest.fixture
def store(database):
    new_store = DeliveryStore(database)
    new_store.create_indexes()
    return new_store


@pytest.fixture
def keycloak():
    with FakeKeycloak() as server:
        yield server


@pytest.fixture
def api(mongodb_url, database, keycloak):
    """Client HTTP du service entier, branché sur le faux Keycloak et sur la base du test."""
    with override_settings(
        MONGODB_URL=mongodb_url,
        MONGODB_DATABASE=database.name,
        AUTH_AUTHORITY=keycloak.authority,
        AUTH_REQUIRE_HTTPS=False,
    ):
        delivery_store.cache_clear()
        # Une erreur imprévue doit donner la réponse 500 du service, pas une exception dans le test.
        yield Client(raise_request_exception=False)
        delivery_store.cache_clear()
