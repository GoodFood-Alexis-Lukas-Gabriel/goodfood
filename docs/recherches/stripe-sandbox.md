# Stripe : annuler un paiement autorisé

## Question

17/12/2026. Après un timeout de paiement, l'architecture dit « réessayer un
nombre limité de fois, puis annuler » (`docs/architecture-technique.md` §4). Un
timeout ne dit pas si le client a été débité. Peut-on, chez Stripe, autoriser
sans débiter, puis annuler pour que le client ne paie rien ? Sert à APP-4 et
APP-11 de `docs/test-strategy.md` (GF-73).

## Réponse

- Un PaymentIntent créé avec `capture_method=manual` autorise le montant sans le
  prélever ; le prélèvement se fait plus tard, par une capture.
- Un PaymentIntent s'annule (`POST /v1/payment_intents/{id}/cancel`) tant qu'il
  est dans un de ces statuts : `requires_payment_method`, `requires_capture`,
  `requires_confirmation`, `requires_action`, et rarement `processing`.
- En `requires_capture` (autorisé, pas encore prélevé), l'annulation rend
  automatiquement le montant bloqué. Après l'annulation, aucun autre débit
  n'est possible sur ce PaymentIntent.
- Une annulation d'un PaymentIntent déjà annulé ou non annulable renvoie une
  erreur : la compensation doit relire le statut avant d'annuler.
- Webhooks (vérifié le 17/12, pour APP-17) : un même événement peut arriver plus
  d'une fois, et parfois sous deux objets `Event` distincts ; Stripe conseille de
  garder les identifiants traités, ou l'identifiant de `data.object` avec
  `event.type`. La signature (`Stripe-Signature`) se vérifie avec la fonction
  des bibliothèques officielles (`constructEvent()`) : elle ne se fait que si
  notre code l'appelle.

## Sources

- Documentation Stripe, via Context7 (`/websites/stripe`), le 17/12/2026 :
  - https://docs.stripe.com/api/payment_intents/cancel : statuts annulables,
    remboursement automatique du montant bloqué en `requires_capture`.
  - https://docs.stripe.com/payments/place-a-hold-on-a-payment-method :
    `capture_method=manual`, annulation de l'autorisation.
  - https://docs.stripe.com/refunds : section « Cancel a payment ».
  - https://docs.stripe.com/events/manage-webhook-endpoints : événements en
    double, vérification de la signature.

## Limites

- Non vérifié : la durée pendant laquelle une autorisation reste valable avant
  d'expirer, et le comportement du mode Test sur ce point.
- Non vérifié : les webhooks émis lors d'une annulation.

## Pourra resservir pour

- GF-73 (APP-4, APP-11, APP-17), la Saga et Payment (compensations).
