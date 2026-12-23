"""Messages de la Saga, de bout en bout : vrai RabbitMQ, vrai MongoDB, contrats de `apis/events`."""

import json
import time
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from threading import Event
from uuid import uuid4

import pika
import pytest
from delivery_requests import create_delivery
from django.test import override_settings
from jsonschema import Draft202012Validator, FormatChecker
from pika.exceptions import AMQPError
from referencing import Registry, Resource

from deliveries import database as service_database
from deliveries.database import mission_database
from deliveries.delivery_store import DeliveryStore
from deliveries.messaging import worker
from deliveries.messaging.publisher import publish_pending_events
from deliveries.messaging.topology import (
    COMMANDS_EXCHANGE,
    COMMANDS_QUEUE,
    CREATE_DELIVERY_KEY,
    DEAD_LETTER_QUEUE,
    ERROR_HEADER,
    EVENTS_EXCHANGE,
    RETRY_COUNT_HEADER,
    RETRY_QUEUE,
    declare_topology,
)
from deliveries.messaging.worker import run_messaging

EVENTS_DIRECTORY = Path(__file__).parents[3] / "apis" / "events"
# Joue le rôle de la Saga et d'Order : reçoit les événements de Delivery Service.
LISTENER_QUEUE = "test-listener.delivery-events"
COURIER = "courier-1"
RETRY_DELAY_MS = 100
MAX_RETRIES = 2
TIMEOUT_SECONDS = 15


def create_delivery_message(**changes) -> dict:
    """L'exemple du contrat, avec de nouveaux identifiants."""
    example = json.loads((EVENTS_DIRECTORY / "examples" / "create-delivery.v1.json").read_text(encoding="utf-8"))
    return {**example, "eventId": str(uuid4()), "orderId": str(uuid4()), **changes}


def with_payload(**changes) -> dict:
    message = create_delivery_message()
    return {**message, "payload": {**message["payload"], **changes}}


def without(field: str) -> dict:
    message = create_delivery_message()
    del message[field]
    return message


def assert_matches_contract(message: dict, schema_name: str) -> None:
    schemas = [json.loads(path.read_text(encoding="utf-8")) for path in EVENTS_DIRECTORY.glob("*.schema.json")]
    registry = Registry().with_resources((schema["$id"], Resource.from_contents(schema)) for schema in schemas)
    schema = {"$ref": f"https://goodfood.example/events/{schema_name}.schema.json"}
    Draft202012Validator(schema, registry=registry, format_checker=FormatChecker()).validate(message)


class Broker:
    """Ce que la Saga et un administrateur voient de RabbitMQ."""

    def __init__(self, channel):
        self.channel = channel

    def send(self, message: dict | bytes) -> None:
        body = message if isinstance(message, bytes) else json.dumps(message).encode()
        self.channel.basic_publish(COMMANDS_EXCHANGE, CREATE_DELIVERY_KEY, body)

    def receive(self, queue: str = LISTENER_QUEUE):
        """Le prochain message de la file : sa livraison, ses propriétés et son corps. Échoue s'il n'arrive pas."""
        deadline = time.monotonic() + TIMEOUT_SECONDS
        while time.monotonic() < deadline:
            delivery, properties, body = self.channel.basic_get(queue, auto_ack=True)
            if delivery is not None:
                return delivery, properties, body
            time.sleep(0.02)
        pytest.fail(f"Aucun message dans {queue}")

    def receive_event(self) -> dict:
        _, _, body = self.receive()
        return json.loads(body)

    def message_count(self, queue: str) -> int:
        return self.channel.queue_declare(queue, passive=True).method.message_count

    def has_no_failed_message(self) -> bool:
        return self.message_count(RETRY_QUEUE) == 0 and self.message_count(DEAD_LETTER_QUEUE) == 0


@pytest.fixture
def broker(rabbitmq_url):
    delivery_queues = (COMMANDS_QUEUE, RETRY_QUEUE, DEAD_LETTER_QUEUE)
    broker_settings = override_settings(
        RABBITMQ_URL=rabbitmq_url, RABBITMQ_RETRY_DELAY_MS=RETRY_DELAY_MS, RABBITMQ_MAX_RETRIES=MAX_RETRIES
    )
    with broker_settings, pika.BlockingConnection(pika.URLParameters(rabbitmq_url)) as connection:
        channel = connection.channel()
        for queue in delivery_queues:
            channel.queue_delete(queue)
        declare_topology(channel, RETRY_DELAY_MS)
        channel.queue_declare(LISTENER_QUEUE, exclusive=True)
        channel.queue_bind(LISTENER_QUEUE, EVENTS_EXCHANGE, "delivery.*")
        yield Broker(channel)
        for queue in delivery_queues:
            channel.queue_delete(queue)


@pytest.fixture
def start_worker(broker, service_on_test_database, monkeypatch):
    """Lance un ou plusieurs consommateurs, arrêtés à la fin du test."""
    monkeypatch.setattr(worker, "RECONNECT_DELAY_SECONDS", 0.2)
    monkeypatch.setattr(worker, "IDLE_CHECK_SECONDS", 0.1)
    stop_requested = Event()

    with ThreadPoolExecutor() as pool:
        runs = []

        def start(count=1):
            runs.extend(pool.submit(run_messaging, stop_requested) for _ in range(count))

        yield start
        stop_requested.set()
        for finished_run in runs:
            finished_run.result(timeout=TIMEOUT_SECONDS)


def test_a_requested_delivery_is_created_and_announced(broker, start_worker, store):
    command = create_delivery_message()
    assert_matches_contract(command, "create-delivery.v1")
    start_worker()

    broker.send(command)

    delivery, properties, body = broker.receive()
    event = json.loads(body)
    assert_matches_contract(event, "delivery-created.v1")
    [created] = store.list_available()
    assert event["payload"] == {"deliveryId": str(created.id)}
    assert created.customer_id == command["payload"]["customerId"]
    assert created.delivery_address == command["payload"]["deliveryAddress"]
    assert (event["orderId"], event["correlationId"]) == (command["orderId"], command["correlationId"])
    assert delivery.routing_key == "delivery.created"
    assert (properties.message_id, properties.type) == (event["eventId"], "DeliveryCreated")
    assert (properties.correlation_id, properties.delivery_mode) == (command["correlationId"], 2)


def test_the_steps_of_the_courier_are_announced_in_order(broker, start_worker, store):
    start_worker()
    created = create_delivery(store)
    store.accept(created.id, COURIER)
    store.confirm_pickup(created.id, COURIER)
    store.confirm_delivery(created.id, COURIER)

    published = [broker.receive() for _ in range(3)]

    assert [delivery.routing_key for delivery, _, _ in published] == [
        "delivery.created",
        "delivery.picked-up",
        "delivery.completed",
    ]
    _, picked_up, completed = (json.loads(body) for _, _, body in published)
    assert_matches_contract(picked_up, "delivery-picked-up.v1")
    assert_matches_contract(completed, "delivery-completed.v1")
    assert completed["payload"] == {"deliveryId": str(created.id), "courierId": COURIER}


def test_the_same_message_received_twice_is_answered_once(broker, start_worker):
    command, next_command = create_delivery_message(), create_delivery_message()
    start_worker()

    broker.send(command)
    broker.send(command)
    # Traité après le doublon : quand sa réponse arrive, le doublon a été vu.
    broker.send(next_command)

    answered_orders = [broker.receive_event()["orderId"] for _ in range(2)]
    assert answered_orders == [command["orderId"], next_command["orderId"]]
    assert broker.has_no_failed_message()


def test_a_new_request_for_the_same_order_repeats_the_answer(broker, start_worker):
    command = create_delivery_message()
    start_worker()

    broker.send(command)
    broker.send({**command, "eventId": str(uuid4())})

    first_answer, second_answer = broker.receive_event(), broker.receive_event()
    assert first_answer["payload"] == second_answer["payload"]
    assert first_answer["eventId"] != second_answer["eventId"]


def test_simultaneous_workers_create_one_delivery_per_order(broker, start_worker, database):
    commands = [create_delivery_message() for _ in range(10)]
    # Pour chaque commande : le message, son doublon, et une nouvelle demande.
    messages = [message for command in commands for message in (command, command, {**command, "eventId": str(uuid4())})]
    start_worker(count=4)

    for message in messages:
        broker.send(message)

    # Une réponse par eventId distinct. Deux consommateurs peuvent publier la même : on compte les identifiants.
    answers = {}
    while len(answers) < 2 * len(commands):
        answer = broker.receive_event()
        answers[answer["eventId"]] = answer["payload"]["deliveryId"]
    assert len(set(answers.values())) == len(commands)
    assert database["deliveries"].count_documents({}) == len(commands)
    assert broker.has_no_failed_message()


ADDRESS = {"street": "12 rue Faidherbe", "city": "Lille"}


@pytest.mark.parametrize(
    "message",
    [
        pytest.param(b"{", id="JSON illisible"),
        pytest.param(b"\xff\xfe", id="pas de l'UTF-8"),
        pytest.param(b"[]", id="pas un objet"),
        pytest.param(without("orderId"), id="orderId absent"),
        pytest.param(without("payload"), id="payload absent"),
        pytest.param(create_delivery_message(correlationId=""), id="correlationId vide"),
        pytest.param(create_delivery_message(eventType="CancelDelivery"), id="type inconnu"),
        pytest.param(create_delivery_message(eventVersion=2), id="version inconnue"),
        pytest.param(create_delivery_message(payload={}), id="payload vide"),
        pytest.param(with_payload(cardNumber="x"), id="champ inattendu"),
        pytest.param(with_payload(customerId=""), id="client vide"),
        pytest.param(with_payload(restaurantId="12"), id="restaurant invalide"),
        pytest.param(with_payload(restaurantId=12), id="restaurant en nombre"),
        pytest.param(with_payload(restaurantName="x" * 121), id="nom de restaurant trop long"),
        pytest.param(with_payload(pickupAddress=None), id="adresse absente"),
        pytest.param(with_payload(pickupAddress={"street": "12 rue Faidherbe"}), id="ville absente"),
        pytest.param(with_payload(deliveryAddress={**ADDRESS, "street": ""}), id="rue vide"),
        pytest.param(with_payload(deliveryAddress={**ADDRESS, "postalCode": 59000}), id="code postal en nombre"),
        pytest.param(with_payload(deliveryAddress={**ADDRESS, "country": "DE"}), id="pays hors franchise"),
        pytest.param(with_payload(deliveryAddress={**ADDRESS, "phone": "x"}), id="champ d'adresse inattendu"),
    ],
)
def test_an_unprocessable_message_goes_straight_to_the_dead_letters(broker, start_worker, store, message):
    start_worker()

    broker.send(message)

    _, properties, body = broker.receive(DEAD_LETTER_QUEUE)
    assert body == (message if isinstance(message, bytes) else json.dumps(message).encode())
    assert properties.headers[ERROR_HEADER]
    assert RETRY_COUNT_HEADER not in properties.headers
    assert store.list_available() == []


def test_a_retry_can_succeed(broker, start_worker, monkeypatch):
    create, failures = DeliveryStore.create, []

    def fail_once(self, request):
        if not failures:
            failures.append(RuntimeError("panne simulée"))
            raise failures[0]
        return create(self, request)

    monkeypatch.setattr(DeliveryStore, "create", fail_once)
    start_worker()

    broker.send(create_delivery_message())

    assert broker.receive_event()["eventType"] == "DeliveryCreated"
    assert len(failures) == 1


def test_an_error_that_never_stops_is_announced_and_does_not_block_the_queue(broker, start_worker, monkeypatch):
    """APP-13 de la stratégie de tests."""
    create, attempts = DeliveryStore.create, []
    failing, next_command = create_delivery_message(), create_delivery_message()

    def fail_for_one_order(self, request):
        if str(request.order_id) == failing["orderId"]:
            attempts.append(request.request_id)
            raise RuntimeError("panne simulée")
        return create(self, request)

    monkeypatch.setattr(DeliveryStore, "create", fail_for_one_order)
    start_worker()

    broker.send(failing)
    broker.send(next_command)

    next_answer, failure = broker.receive_event(), broker.receive_event()
    assert (next_answer["eventType"], next_answer["orderId"]) == ("DeliveryCreated", next_command["orderId"])
    assert_matches_contract(failure, "delivery-failed.v1")
    assert (failure["orderId"], failure["correlationId"]) == (failing["orderId"], failing["correlationId"])
    assert failure["payload"] == {"reason": "INTERNAL_ERROR"}
    assert len(attempts) == 1 + MAX_RETRIES


def test_a_database_that_stays_down_is_announced(broker, start_worker, monkeypatch, caplog):
    monkeypatch.setattr(service_database, "SERVER_SELECTION_TIMEOUT_MS", 200)
    with override_settings(MONGODB_URL="mongodb://delivery:mot-de-passe-secret@127.0.0.1:1"):
        mission_database.cache_clear()
        start_worker()

        broker.send(create_delivery_message())

        failure = broker.receive_event()
    assert failure["eventType"] == "DeliveryFailed"
    assert failure["payload"] == {"reason": "DATABASE_UNAVAILABLE"}
    assert "mot-de-passe-secret" not in caplog.text


def test_an_event_survives_a_broker_failure(broker, start_worker, store, rabbitmq_url):
    """APP-12 de la stratégie de tests."""
    created = create_delivery(store)
    with pika.BlockingConnection(pika.URLParameters(rabbitmq_url)) as lost_connection:
        lost_channel = lost_connection.channel()
    with pytest.raises(AMQPError):
        publish_pending_events(lost_channel, store)
    assert len(store.list_pending_events()) == 1

    start_worker()

    assert broker.receive_event()["payload"] == {"deliveryId": str(created.id)}


def test_a_published_event_is_not_published_again(broker, store):
    create_delivery(store)

    publish_pending_events(broker.channel, store)
    publish_pending_events(broker.channel, store)

    broker.receive()
    assert broker.message_count(LISTENER_QUEUE) == 0
    assert store.list_pending_events() == []


def test_the_worker_reconnects_when_the_broker_comes_back(broker, start_worker, rabbitmq_url):
    with override_settings(RABBITMQ_URL="amqp://localhost:1/?connection_attempts=1"):
        start_worker()
        broker.send(create_delivery_message())
        time.sleep(0.5)
        assert broker.message_count(COMMANDS_QUEUE) == 1

    assert broker.receive_event()["eventType"] == "DeliveryCreated"
