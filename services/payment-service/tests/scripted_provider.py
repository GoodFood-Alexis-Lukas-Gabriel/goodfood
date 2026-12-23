from payments.providers import PaymentProvider, PaymentRequest, PaymentResult


class ScriptedProvider(PaymentProvider):
    """Rend les réponses données, dans l'ordre, puis répète la dernière. Garde les demandes reçues."""

    name = "scripted"

    def __init__(self, *results: PaymentResult):
        self._results = list(results)
        self.requests: list[PaymentRequest] = []

    def authorize(self, request: PaymentRequest) -> PaymentResult:
        self.requests.append(request)
        is_last_result = len(self._results) == 1
        return self._results[0] if is_last_result else self._results.pop(0)
