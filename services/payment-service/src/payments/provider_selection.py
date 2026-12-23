from django.conf import settings
from django.core.exceptions import ImproperlyConfigured

from payments.mock_provider import MockPaymentProvider
from payments.providers import PaymentProvider

PROVIDERS_BY_NAME: dict[str, type[PaymentProvider]] = {
    MockPaymentProvider.name: MockPaymentProvider,
}


def configured_payment_provider() -> PaymentProvider:
    """Crée le prestataire nommé par `PAYMENT_PROVIDER`. Un nom inconnu est une erreur, jamais un repli silencieux."""
    provider_class = PROVIDERS_BY_NAME.get(settings.PAYMENT_PROVIDER)
    if provider_class is None:
        known_names = ", ".join(sorted(PROVIDERS_BY_NAME))
        raise ImproperlyConfigured(
            f"PAYMENT_PROVIDER vaut « {settings.PAYMENT_PROVIDER} ». Valeurs possibles : {known_names}."
        )
    return provider_class()
