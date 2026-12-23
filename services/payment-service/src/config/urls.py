from django.urls import path

from payments.stripe_webhook import stripe_webhook

urlpatterns = [
    path("webhooks/stripe", stripe_webhook),
]
