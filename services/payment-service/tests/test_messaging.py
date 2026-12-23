"""Messages de la Saga, de bout en bout : vrai RabbitMQ, vrai PostgreSQL, contrats de `apis/events`."""

import json
import signal
import time
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from threading import Barrier, Event, Timer
from uuid import uuid4

import pika
import pytest
from django.core.management import call_command
from django.db import connection
from jsonschema import Draft202012Validator, FormatChecker
from pika.exceptions import AMQPError
from referencing import Registry, Resource
from scripted_provider import ScriptedProvider

from payments.messaging import payment_commands, worker
from payments.messaging.outbox import publish_pending_messages
from payments.messaging.topology import (
    COMMANDS_EXCHANGE,
    COMMANDS_QUEUE,
    DEAD_LETTER_QUEUE,
    ERROR_HEADER,
    EVENTS_EXCHANGE,
    INITIATE_PAYMENT_KEY,
    RETRY_COUNT_HEADER,
    RETRY_QUEUE,
    declare_topology,
)
from payments.messaging.worker import run_messaging
from payments.mock_provider import MockPaymentProvider
from payments.models import OutboxMessage, Payment, PaymentStatus, ProcessedMessage
from payments.providers import PaymentRequest, PaymentResult

pytestmark = pytest.mark.django_db(transaction=True)

EVENTS_DIRECTORY = Path(__file__).parents[3] / "apis" / "events"
# Joue le rôle de la Saga : reçoit les réponses de Payment Service.
SAGA_QUEUE = "test-saga.payment-answers"
RETRY_DELAY_MS = 100
MAX_RETRIES = 2
TIMEOUT_SECONDS = 15


def initiate_payment(**changes) -> dict:
    """L'exemple du contrat, avec de nouveaux identifiants."""
    example = json.loads((EVENTS_DIRECTORY / "examples" / "initiate-payment.v1.json").read_text(encoding="utf-8"))
    return {**example, "eventId": str(uuid4()), "orderId": str(uuid4()), **changes}


def euros(amount: float) -> dict:
    return {"amount": amount, "currency": "EUR"}


def assert_matches_contract(message: dict, schema_name: str) -> None:
    schemas = [json.loads(path.read_text(encoding="utf-8")) for path in EVENTS_DIRECTORY.glob("*.schema.json")]
    registry = Registry().with_resources((schema["$id"], Resource.from_contents(schema)) for schema in schemas)
    schema = {"$ref": f"urn:goodfood:events:{schema_name}"}
    Draft202012Validator(schema, registry=registry, format_checker=FormatChecker()).validate(message)


class Broker:
    """Ce que la Saga et un administrateur voient de RabbitMQ."""

    def __init__(self, channel):
        self.channel = channel

    def send(self, message: dict | bytes, headers: dict | None = None) -> None:
        body = message if isinstance(message, bytes) else json.dumps(message).encode()
        self.channel.basic_publish(COMMANDS_EXCHANGE, INITIATE_PAYMENT_KEY, body, pika.BasicProperties(headers=headers))

    def receive(self, queue: str = SAGA_QUEUE):
        """Le prochain message de la file : ses propriétés et son corps. Échoue s'il n'arrive pas."""
        deadline = time.monotonic() + TIMEOUT_SECONDS
        while time.monotonic() < deadline:
            delivery, properties, body = self.channel.basic_get(queue, auto_ack=True)
            if delivery is not None:
                return properties, body
            time.sleep(0.02)
        pytest.fail(f"Aucun message dans {queue}")

    def receive_answer(self) -> dict:
        _, body = self.receive()
        return json.loads(body)

    def message_count(self, queue: str) -> int:
        return self.channel.queue_declare(queue, passive=True).method.message_count

    def has_no_failed_message(self) -> bool:
        return self.message_count(RETRY_QUEUE) == 0 and self.message_count(DEAD_LETTER_QUEUE) == 0


@pytest.fixture
def broker(rabbitmq_url, settings):
    settings.RABBITMQ_URL = rabbitmq_url
    settings.RABBITMQ_RETRY_DELAY_MS = RETRY_DELAY_MS
    settings.RABBITMQ_MAX_RETRIES = MAX_RETRIES
    payment_queues = (COMMANDS_QUEUE, RETRY_QUEUE, DEAD_LETTER_QUEUE)

    with pika.BlockingConnection(pika.URLParameters(rabbitmq_url)) as broker_connection:
        channel = broker_connection.channel()
        for queue in payment_queues:
            channel.queue_delete(queue)
        declare_topology(channel, RETRY_DELAY_MS)
        channel.queue_declare(SAGA_QUEUE, exclusive=True)
        channel.queue_bind(SAGA_QUEUE, EVENTS_EXCHANGE, "payment.*")
        yield Broker(channel)
        for queue in payment_queues:
            channel.queue_delete(queue)


@pytest.fixture
def start_worker(broker, monkeypatch):
    """Lance un ou plusieurs consommateurs, arrêtés à la fin du test."""
    monkeypatch.setattr(worker, "RECONNECT_DELAY_SECONDS", 0.2)
    monkeypatch.setattr(worker, "IDLE_CHECK_SECONDS", 0.1)
    stop_requested = Event()

    def run(provider):
        try:
            run_messaging(provider, stop_requested)
        finally:
            connection.close()

    with ThreadPoolExecutor() as pool:
        runs = []

        def start(provider, count=1):
            runs.extend(pool.submit(run, provider) for _ in range(count))

        yield start
        stop_requested.set()
        for finished_run in runs:
            finished_run.result(timeout=TIMEOUT_SECONDS)


def wait_until_all_is_processed(broker: Broker, *event_ids: str) -> None:
    deadline = time.monotonic() + TIMEOUT_SECONDS
    while time.monotonic() < deadline:
        processed_count = ProcessedMessage.objects.filter(pk__in=event_ids).count()
        has_pending_answer = OutboxMessage.objects.filter(published_at=None).exists()
        if processed_count == len(set(event_ids)) and not has_pending_answer:
            if broker.message_count(COMMANDS_QUEUE) == 0:
                return
        time.sleep(0.02)
    pytest.fail("Les messages n'ont pas tous été traités")


def test_an_authorized_payment_is_announced(broker, start_worker):
    command = initiate_payment()
    assert_matches_contract(command, "initiate-payment:v1")
    start_worker(MockPaymentProvider())

    broker.send(command)

    properties, body = broker.receive()
    answer = json.loads(body)
    assert_matches_contract(answer, "payment-authorized:v1")
    payment = Payment.objects.get(order_id=command["orderId"])
    assert payment.status == PaymentStatus.AUTHORIZED
    assert answer["payload"] == {"paymentId": str(payment.pk)}
    assert (answer["orderId"], answer["correlationId"]) == (command["orderId"], command["correlationId"])
    assert (properties.message_id, properties.type) == (answer["eventId"], "PaymentAuthorized")
    assert (properties.correlation_id, properties.delivery_mode) == (command["correlationId"], 2)


def test_a_declined_payment_is_announced(broker, start_worker):
    start_worker(MockPaymentProvider())

    broker.send(initiate_payment(payload=euros(150)))

    answer = broker.receive_answer()
    assert_matches_contract(answer, "payment-failed:v1")
    assert (answer["payload"]["failure"], answer["payload"]["reason"]) == ("DECLINED", "CARD_LIMIT_EXCEEDED")


def test_an_unavailable_provider_is_retried_then_abandoned(broker, start_worker):
    provider = ScriptedProvider(PaymentResult.error("TIMEOUT"))
    command = initiate_payment()
    start_worker(provider)

    broker.send(command)

    answer = broker.receive_answer()
    assert_matches_contract(answer, "payment-failed:v1")
    assert (answer["payload"]["failure"], answer["payload"]["reason"]) == ("UNAVAILABLE", "TIMEOUT")
    assert Payment.objects.get(order_id=command["orderId"]).status == PaymentStatus.UNAVAILABLE
    assert len(provider.requests) == 1 + MAX_RETRIES
    assert len({request.idempotency_key for request in provider.requests}) == 1
    assert provider.canceled_requests == provider.requests[-1:]


def test_a_retry_can_succeed(broker, start_worker):
    provider = ScriptedProvider(PaymentResult.error("TIMEOUT"), PaymentResult.authorized("ref-1"))
    start_worker(provider)

    broker.send(initiate_payment())

    assert broker.receive_answer()["eventType"] == "PaymentAuthorized"
    first_request, retry = provider.requests
    assert first_request.idempotency_key == retry.idempotency_key


def test_the_same_message_received_twice_pays_once(broker, start_worker):
    provider = ScriptedProvider(PaymentResult.authorized("ref-1"))
    command, next_command = initiate_payment(), initiate_payment()
    start_worker(provider)

    broker.send(command)
    broker.send(command)
    # Traité après le doublon : quand sa réponse arrive, le doublon a été vu.
    broker.send(next_command)

    answered_orders = [broker.receive_answer()["orderId"] for _ in range(2)]
    assert answered_orders == [command["orderId"], next_command["orderId"]]
    assert len(provider.requests) == 2
    assert broker.has_no_failed_message()


def test_a_new_request_for_a_settled_payment_repeats_the_answer(broker, start_worker):
    provider = ScriptedProvider(PaymentResult.declined("INSUFFICIENT_FUNDS"), PaymentResult.authorized("ref-1"))
    command = initiate_payment()
    start_worker(provider)

    broker.send(command)
    broker.send({**command, "eventId": str(uuid4())})

    first_answer, second_answer = broker.receive_answer(), broker.receive_answer()
    assert first_answer["payload"] == second_answer["payload"]
    assert first_answer["eventId"] != second_answer["eventId"]
    assert len(provider.requests) == 1


def test_another_amount_for_the_same_order_goes_to_the_dead_letters(broker, start_worker):
    command = initiate_payment(payload=euros(20))
    start_worker(MockPaymentProvider())
    broker.send(command)
    broker.receive_answer()

    broker.send({**command, "eventId": str(uuid4()), "payload": euros(30)})

    properties, _ = broker.receive(DEAD_LETTER_QUEUE)
    assert "autre montant" in properties.headers[ERROR_HEADER]
    assert Payment.objects.get(order_id=command["orderId"]).amount == 20


def without(field: str) -> dict:
    command = initiate_payment()
    del command[field]
    return command


@pytest.mark.parametrize(
    "message",
    [
        pytest.param(b"{", id="JSON illisible"),
        pytest.param(b"\xff\xfe", id="pas de l'UTF-8"),
        pytest.param(b"[]", id="pas un objet"),
        pytest.param(without("orderId"), id="orderId absent"),
        pytest.param(without("payload"), id="payload absent"),
        pytest.param(initiate_payment(eventId=12), id="eventId invalide"),
        pytest.param(initiate_payment(correlationId=""), id="correlationId vide"),
        pytest.param(initiate_payment(correlationId="a\x00b"), id="correlationId avec un caractère de contrôle"),
        pytest.param(initiate_payment(correlationId="\u20ac" * 100), id="correlationId trop long pour AMQP"),
        pytest.param(initiate_payment(eventType="CapturePayment"), id="type inconnu"),
        pytest.param(initiate_payment(eventVersion=2), id="version inconnue"),
        pytest.param(initiate_payment(payload=euros(0)), id="montant nul"),
        pytest.param(initiate_payment(payload=euros(10.001)), id="trop de décimales"),
        pytest.param(initiate_payment(payload=euros(float("nan"))), id="NaN"),
        pytest.param(initiate_payment(payload={"amount": "27.30", "currency": "EUR"}), id="montant en texte"),
        pytest.param(initiate_payment(payload={"amount": True, "currency": "EUR"}), id="montant booléen"),
        pytest.param(initiate_payment(payload={"amount": 10, "currency": "USD"}), id="autre devise"),
        pytest.param(initiate_payment(payload={**euros(10), "cardNumber": "x"}), id="champ inattendu"),
    ],
)
def test_an_unprocessable_message_goes_straight_to_the_dead_letters(broker, start_worker, message):
    provider = ScriptedProvider(PaymentResult.authorized("ref-1"))
    start_worker(provider)

    broker.send(message)

    properties, body = broker.receive(DEAD_LETTER_QUEUE)
    assert body == (message if isinstance(message, bytes) else json.dumps(message).encode())
    assert properties.headers[ERROR_HEADER]
    assert RETRY_COUNT_HEADER not in properties.headers
    assert provider.requests == []
    assert not Payment.objects.exists()


def test_an_unexpected_error_is_retried_then_goes_to_the_dead_letters(broker, start_worker, monkeypatch):
    def fail(*_):
        raise RuntimeError("panne simulée")

    monkeypatch.setattr(payment_commands, "settle_and_answer", fail)
    provider = ScriptedProvider(PaymentResult.authorized("ref-1"))
    start_worker(provider)

    broker.send(initiate_payment())

    properties, _ = broker.receive(DEAD_LETTER_QUEUE)
    assert (properties.headers[RETRY_COUNT_HEADER], properties.headers[ERROR_HEADER]) == (MAX_RETRIES, "RuntimeError")
    assert len(provider.requests) == 1 + MAX_RETRIES


def test_a_failure_while_saving_the_answer_leaves_nothing_half_done(broker, start_worker, monkeypatch):
    """Le prestataire a accepté, mais l'outbox échoue une fois : le statut ne doit pas être gardé sans sa réponse."""
    create_outbox_message = OutboxMessage.objects.create
    failures = []

    def fail_once(**values):
        if not failures:
            failures.append(RuntimeError("panne simulée"))
            raise failures[0]
        return create_outbox_message(**values)

    monkeypatch.setattr(OutboxMessage.objects, "create", fail_once)
    provider = ScriptedProvider(PaymentResult.authorized("ref-1"))
    command = initiate_payment()
    start_worker(provider)

    broker.send(command)

    assert broker.receive_answer()["eventType"] == "PaymentAuthorized"
    # Deux appels au prestataire : la première autorisation a bien été annulée en base.
    first_request, retry = provider.requests
    assert first_request.idempotency_key == retry.idempotency_key


def test_simultaneous_workers_pay_each_order_once(broker, start_worker):
    commands = [initiate_payment() for _ in range(10)]
    # Pour chaque commande : le message, son doublon, et une nouvelle demande.
    messages = [message for command in commands for message in (command, command, {**command, "eventId": str(uuid4())})]
    start_worker(MockPaymentProvider(), count=4)

    for message in messages:
        broker.send(message)

    wait_until_all_is_processed(broker, *(message["eventId"] for message in messages))
    assert Payment.objects.filter(status=PaymentStatus.AUTHORIZED).count() == len(commands)
    # Une réponse par eventId distinct : le doublon n'en ajoute pas.
    assert OutboxMessage.objects.count() == 2 * len(commands)
    assert broker.has_no_failed_message()


class SimultaneousProvider(MockPaymentProvider):
    """Répond à deux consommateurs au même instant : ils enregistrent ensuite leur résultat en même temps."""

    def __init__(self):
        self._both_consumers = Barrier(2)

    def authorize(self, request: PaymentRequest) -> PaymentResult:
        self._both_consumers.wait(timeout=TIMEOUT_SECONDS)
        return super().authorize(request)


def test_two_workers_paying_the_same_order_at_once_both_succeed(broker, start_worker, settings):
    # Aucun nouvel essai permis : le moindre conflit entre les deux consommateurs finirait en DLQ.
    settings.RABBITMQ_MAX_RETRIES = 0
    start_worker(SimultaneousProvider(), count=2)

    for _ in range(20):
        command = initiate_payment()
        broker.send(command)
        broker.send({**command, "eventId": str(uuid4())})

        first_answer, second_answer = broker.receive_answer(), broker.receive_answer()
        assert first_answer["payload"] == second_answer["payload"]

    assert broker.has_no_failed_message()


def test_a_duplicate_arriving_while_the_first_copy_finishes_is_ignored(monkeypatch):
    body = json.dumps(initiate_payment()).encode()
    provider = MockPaymentProvider()
    find_or_start_payment = payment_commands.find_or_start_payment

    def finish_first_copy_then_find(*args):
        monkeypatch.setattr(payment_commands, "find_or_start_payment", find_or_start_payment)
        payment_commands.handle_payment_command(body, provider, is_last_attempt=False)
        return find_or_start_payment(*args)

    # Le doublon a déjà passé le premier contrôle quand l'autre exemplaire se termine.
    monkeypatch.setattr(payment_commands, "find_or_start_payment", finish_first_copy_then_find)
    payment_commands.handle_payment_command(body, provider, is_last_attempt=False)

    assert OutboxMessage.objects.count() == 1


def test_an_answer_survives_a_broker_failure(broker, start_worker, settings):
    command = initiate_payment()
    provider = MockPaymentProvider()
    payment_commands.handle_payment_command(json.dumps(command).encode(), provider, is_last_attempt=False)
    with pika.BlockingConnection(pika.URLParameters(settings.RABBITMQ_URL)) as lost_connection:
        lost_channel = lost_connection.channel()
    with pytest.raises(AMQPError):
        publish_pending_messages(lost_channel)
    assert OutboxMessage.objects.get().published_at is None

    start_worker(provider)

    assert broker.receive_answer()["orderId"] == command["orderId"]


def test_the_worker_reconnects_when_the_broker_comes_back(broker, start_worker, settings):
    available_url = settings.RABBITMQ_URL
    settings.RABBITMQ_URL = "amqp://localhost:1/?connection_attempts=1"
    start_worker(MockPaymentProvider())
    broker.send(initiate_payment())
    time.sleep(0.5)
    assert broker.message_count(COMMANDS_QUEUE) == 1

    settings.RABBITMQ_URL = available_url

    assert broker.receive_answer()["eventType"] == "PaymentAuthorized"


def test_the_command_stops_on_sigterm(broker):
    previous_handlers = {number: signal.getsignal(number) for number in (signal.SIGINT, signal.SIGTERM)}
    stop_timer = Timer(1, signal.raise_signal, [signal.SIGTERM])
    stop_timer.start()
    try:
        call_command("run_messaging")
    finally:
        stop_timer.join()
        for number, handler in previous_handlers.items():
            signal.signal(number, handler)
