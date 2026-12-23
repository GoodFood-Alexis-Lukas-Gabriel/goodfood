from django.urls import path

from payments import health
from payments.stripe_webhook import stripe_webhook

urlpatterns = [
    path("health/live", health.live),
    path("health/ready", health.ready),
    path("webhooks/stripe", stripe_webhook),
]
