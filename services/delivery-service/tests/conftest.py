import os
from uuid import uuid4

import django
import pytest
from django.test import Client, override_settings
from fake_keycloak import FakeKeycloak
from testcontainers.community.mongodb import MongoDbContainer
from testcontainers.community.rabbitmq import RabbitMqContainer

from deliveries.database import connect, mission_database
from deliveries.delivery_store import DeliveryStore

os.environ.setdefault("DJANGO_SETTINGS_MODULE", "config.settings")
django.setup()

MONGODB_IMAGE = "mongo:8.0"
# La même que les tests de Payment.
RABBITMQ_IMAGE = "rabbitmq:4-management-alpine"


@pytest.fixture(scope="session")
def mongodb_url():
    """Vrai MongoDB : celui de MONGODB_URL s'il est donné, sinon un conteneur jetable."""
    if "MONGODB_URL" in os.environ:
        yield os.environ["MONGODB_URL"]
        return

    with MongoDbContainer(MONGODB_IMAGE) as mongodb:
        yield mongodb.get_connection_url()


@pytest.fixture(scope="session")
def rabbitmq_url():
    """Vrai broker : celui de RABBITMQ_URL s'il est donné, sinon un conteneur jetable."""
    if "RABBITMQ_URL" in os.environ:
        yield os.environ["RABBITMQ_URL"]
        return

    with RabbitMqContainer(RABBITMQ_IMAGE) as rabbitmq:
        host, port = rabbitmq.get_container_host_ip(), rabbitmq.get_exposed_port(rabbitmq.port)
        yield f"amqp://{rabbitmq.username}:{rabbitmq.password}@{host}:{port}/"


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
def service_on_test_database(mongodb_url, database):
    """Le service lit et écrit dans la base du test."""
    with override_settings(MONGODB_URL=mongodb_url, MONGODB_DATABASE=database.name):
        mission_database.cache_clear()
        yield
        mission_database.cache_clear()


@pytest.fixture
def api(service_on_test_database, keycloak):
    """Client HTTP du service entier, branché sur le faux Keycloak et sur la base du test."""
    with override_settings(AUTH_AUTHORITY=keycloak.authority, AUTH_REQUIRE_HTTPS=False):
        # Une erreur imprévue doit donner la réponse 500 du service, pas une exception dans le test.
        yield Client(raise_request_exception=False)
