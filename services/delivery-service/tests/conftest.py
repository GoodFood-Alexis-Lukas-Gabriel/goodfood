import os
from uuid import uuid4

import pytest
from testcontainers.community.mongodb import MongoDbContainer

from deliveries.database import connect
from deliveries.delivery_store import DeliveryStore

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
    delivery_store = DeliveryStore(database)
    delivery_store.create_indexes()
    return delivery_store
