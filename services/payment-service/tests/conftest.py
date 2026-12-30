import os

import pytest
from django.conf import settings
from fake_stripe import FakeStripe, provider_for
from testcontainers.community.postgres import PostgresContainer
from testcontainers.community.rabbitmq import RabbitMqContainer

# La même que les tests de Catalog et d'Order.
POSTGRES_IMAGE = "postgres:17-alpine"
RABBITMQ_IMAGE = "rabbitmq:4-management-alpine"


@pytest.fixture(scope="session")
def django_db_modify_db_settings():
    """Vraie base PostgreSQL : celle de DATABASE_HOST si elle est donnée, sinon un conteneur jetable."""
    if "DATABASE_HOST" in os.environ:
        yield
        return

    with PostgresContainer(POSTGRES_IMAGE) as postgres:
        settings.DATABASES["default"].update(
            HOST=postgres.get_container_host_ip(),
            PORT=postgres.get_exposed_port(5432),
            NAME=postgres.dbname,
            USER=postgres.username,
            PASSWORD=postgres.password,
        )
        yield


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
def fake_stripe():
    with FakeStripe() as server:
        yield server


@pytest.fixture
def provider(fake_stripe):
    return provider_for(fake_stripe)
