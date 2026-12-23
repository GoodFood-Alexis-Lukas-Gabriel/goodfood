from collections.abc import Callable

from django.conf import settings
from django.core.exceptions import ImproperlyConfigured

from payments.mock_provider import MockPaymentProvider
from payments.providers import PaymentProvider
from payments.stripe_provider import StripePaymentProvider, configured_stripe_provider

PROVIDER_FACTORIES: dict[str, Callable[[], PaymentProvider]] = {
    MockPaymentProvider.name: MockPaymentProvider,
    StripePaymentProvider.name: configured_stripe_provider,
}


def configured_payment_provider() -> PaymentProvider:
    """Crée le prestataire nommé par `PAYMENT_PROVIDER`. Un nom inconnu est une erreur, jamais un repli silencieux."""
    create_provider = PROVIDER_FACTORIES.get(settings.PAYMENT_PROVIDER)
    if create_provider is None:
        known_names = ", ".join(sorted(PROVIDER_FACTORIES))
        raise ImproperlyConfigured(
            f"PAYMENT_PROVIDER vaut « {settings.PAYMENT_PROVIDER} ». Valeurs possibles : {known_names}."
        )
    return create_provider()
