import os

import pytest
from django.conf import settings
from testcontainers.community.postgres import PostgresContainer

# La même que les tests de Catalog et d'Order.
POSTGRES_IMAGE = "postgres:17-alpine"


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
