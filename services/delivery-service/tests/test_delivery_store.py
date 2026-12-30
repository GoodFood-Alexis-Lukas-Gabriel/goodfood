from collections.abc import Callable
from concurrent.futures import ThreadPoolExecutor
from dataclasses import replace
from threading import Barrier
from uuid import uuid4

import pytest
from delivery_requests import create_delivery, new_request

from deliveries.delivery import (
    AlreadyAcceptedError,
    Delivery,
    DeliveryNotFoundError,
    DeliveryStatus,
    InvalidTransitionError,
    NotAssignedCourierError,
)
from deliveries.delivery_store import AVAILABLE_LIST_LIMIT

COURIER = "courier-1"
OTHER_COURIER = "courier-2"
SIMULTANEOUS_CALLS = 20


def published_events(database) -> list[str]:
    return [event["eventType"] for document in database["deliveries"].find() for event in document["pendingEvents"]]


def run_simultaneously(action: Callable[[int], object]) -> list[object]:
    """Lance l'action dans plusieurs threads qui partent ensemble. Une exception est rendue comme un résultat."""
    all_ready = Barrier(SIMULTANEOUS_CALLS)

    def run(number: int) -> object:
        all_ready.wait()
        try:
            return action(number)
        except Exception as error:
            return error

    with ThreadPoolExecutor(SIMULTANEOUS_CALLS) as threads:
        return list(threads.map(run, range(SIMULTANEOUS_CALLS)))


def test_a_request_creates_an_available_delivery(store, database):
    request = new_request()

    assert store.create(request) is True

    [delivery] = store.list_available()
    assert delivery.order_id == request.order_id
    assert delivery.customer_id == request.customer_id
    assert delivery.pickup_address == request.pickup_address
    assert delivery.delivery_address == request.delivery_address
    assert delivery.status is DeliveryStatus.AVAILABLE
    assert delivery.courier_id is None
    [event] = database["deliveries"].find_one()["pendingEvents"]
    assert event["eventType"] == "DeliveryCreated"
    assert event["payload"] == {"deliveryId": str(delivery.id)}


def test_the_same_request_received_twice_is_ignored(store, database):
    request = new_request()
    store.create(request)

    assert store.create(request) is False

    assert published_events(database) == ["DeliveryCreated"]


def test_a_new_request_for_the_same_order_answers_again_without_a_second_delivery(store, database):
    request = new_request()
    store.create(request)

    assert store.create(replace(request, request_id=uuid4())) is True

    [document] = database["deliveries"].find()
    first_answer, second_answer = document["pendingEvents"]
    assert first_answer["payload"] == second_answer["payload"] == {"deliveryId": str(document["_id"])}
    assert first_answer["eventId"] != second_answer["eventId"]


def test_simultaneous_requests_for_one_order_create_one_delivery(store, database):
    request = new_request()

    results = run_simultaneously(lambda _: store.create(request))

    assert results.count(True) == 1
    assert results.count(False) == SIMULTANEOUS_CALLS - 1
    assert published_events(database) == ["DeliveryCreated"]


def test_the_oldest_available_deliveries_are_listed_first(store):
    requests = [new_request() for _ in range(3)]
    for request in requests:
        store.create(request)
    oldest, *_ = store.list_available()
    store.accept(oldest.id, COURIER)

    listed_orders = [delivery.order_id for delivery in store.list_available()]

    assert listed_orders == [request.order_id for request in requests[1:]]


def test_the_list_of_available_deliveries_is_bounded(store):
    for _ in range(AVAILABLE_LIST_LIMIT + 1):
        store.create(new_request())

    assert len(store.list_available()) == AVAILABLE_LIST_LIMIT


def test_a_courier_finds_only_their_own_deliveries_in_progress(store):
    mine, finished, other = (create_delivery(store) for _ in range(3))
    store.accept(mine.id, COURIER)
    store.accept(finished.id, COURIER)
    store.confirm_pickup(finished.id, COURIER)
    store.confirm_delivery(finished.id, COURIER)
    store.accept(other.id, OTHER_COURIER)

    assert [delivery.id for delivery in store.list_in_progress(COURIER)] == [mine.id]


def test_only_one_of_many_simultaneous_couriers_gets_the_delivery(store):
    """APP-8 de la stratégie de tests."""
    delivery = create_delivery(store)

    results = run_simultaneously(lambda number: store.accept(delivery.id, f"courier-{number}"))

    winners = [result for result in results if isinstance(result, Delivery)]
    refusals = [result for result in results if isinstance(result, AlreadyAcceptedError)]
    assert len(winners) == 1
    assert len(refusals) == SIMULTANEOUS_CALLS - 1
    # La mission est bien à celui à qui on l'a confirmée : pour lui, accepter à nouveau ne change rien.
    assert store.accept(delivery.id, winners[0].courier_id) == winners[0]


def test_a_delivery_goes_through_every_step(store, database):
    delivery = create_delivery(store)

    steps = [
        store.accept(delivery.id, COURIER),
        store.confirm_pickup(delivery.id, COURIER),
        store.start_transit(delivery.id, COURIER),
        store.confirm_delivery(delivery.id, COURIER),
    ]

    assert [step.status for step in steps] == ["ACCEPTED", "PICKED_UP", "IN_TRANSIT", "DELIVERED"]
    assert published_events(database) == ["DeliveryCreated", "DeliveryPickedUp", "DeliveryCompleted"]
    completed = database["deliveries"].find_one()["pendingEvents"][-1]
    assert completed["payload"] == {"deliveryId": str(delivery.id), "courierId": COURIER}


def test_a_delivery_can_end_without_any_gps_position(store):
    delivery = create_delivery(store)
    store.accept(delivery.id, COURIER)
    store.confirm_pickup(delivery.id, COURIER)

    assert store.confirm_delivery(delivery.id, COURIER).status is DeliveryStatus.DELIVERED


def test_simultaneous_confirmations_complete_the_delivery_once(store, database):
    """APP-16 de la stratégie de tests."""
    delivery = create_delivery(store)
    store.accept(delivery.id, COURIER)
    store.confirm_pickup(delivery.id, COURIER)

    results = run_simultaneously(lambda _: store.confirm_delivery(delivery.id, COURIER))

    assert {result.status for result in results} == {DeliveryStatus.DELIVERED}
    assert published_events(database).count("DeliveryCompleted") == 1


def test_a_late_pickup_confirmation_does_not_move_the_delivery_back(store, database):
    delivery = create_delivery(store)
    store.accept(delivery.id, COURIER)
    store.confirm_pickup(delivery.id, COURIER)
    store.confirm_delivery(delivery.id, COURIER)

    assert store.confirm_pickup(delivery.id, COURIER).status is DeliveryStatus.DELIVERED
    assert published_events(database).count("DeliveryPickedUp") == 1


@pytest.mark.parametrize("action", ["confirm_pickup", "start_transit", "confirm_delivery"])
def test_another_courier_cannot_move_the_delivery(store, action):
    delivery = create_delivery(store)
    accepted = store.accept(delivery.id, COURIER)

    with pytest.raises(NotAssignedCourierError):
        getattr(store, action)(delivery.id, OTHER_COURIER)

    assert store.accept(delivery.id, COURIER) == accepted


@pytest.mark.parametrize("action", ["start_transit", "confirm_delivery"])
def test_a_step_cannot_be_skipped(store, action):
    delivery = create_delivery(store)
    accepted = store.accept(delivery.id, COURIER)

    with pytest.raises(InvalidTransitionError):
        getattr(store, action)(delivery.id, COURIER)

    assert store.accept(delivery.id, COURIER) == accepted


@pytest.mark.parametrize("action", ["accept", "confirm_pickup", "start_transit", "confirm_delivery"])
def test_an_unknown_delivery_is_reported(store, action):
    with pytest.raises(DeliveryNotFoundError):
        getattr(store, action)(uuid4(), COURIER)


def test_looking_for_pending_events_does_not_read_the_other_deliveries(store, database):
    create_delivery(store)
    [event] = store.list_pending_events()
    store.mark_published(event)

    search = database["deliveries"].find({"pendingEvents.eventId": {"$exists": True}}).explain()

    assert store.list_pending_events() == []
    assert search["executionStats"]["totalDocsExamined"] == 0
