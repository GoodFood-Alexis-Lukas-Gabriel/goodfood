from django.urls import path

from deliveries import health, views

urlpatterns = [
    path("health/live", health.live),
    path("health/ready", health.ready),
    path("deliveries/available", views.list_available),
    path("deliveries/mine", views.list_mine),
    path("deliveries/<uuid:delivery_id>/accept", views.accept),
    path("deliveries/<uuid:delivery_id>/pickup", views.confirm_pickup),
    path("deliveries/<uuid:delivery_id>/complete", views.confirm_delivery),
    path("deliveries/<uuid:delivery_id>/positions", views.send_position),
    path("deliveries/<uuid:delivery_id>/route", views.show_route),
    path("deliveries/by-order/<uuid:order_id>", views.track_order),
    path("deliveries/by-order/<uuid:order_id>/stream", views.stream_order),
]

handler404 = "deliveries.problems.not_found"
handler500 = "deliveries.problems.server_error"
