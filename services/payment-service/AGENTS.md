# Payment Service — Consignes locales IA

Complète les instructions `AGENTS.md` de la racine. Référence : [documentation](../../docs/plan-realisation.md).

- Paiement via `PaymentProvider`, PostgreSQL ; section 2.5 du plan. Stack encore à attribuer.

- Mock déterministe : succès, refus, timeout/indisponibilité. Stripe uniquement en Sandbox/Test ; tests automatisés sans dépendance obligatoire à Internet.

- Consommer `InitiatePayment`, publier `PaymentAuthorized` ou `PaymentFailed`, conserver les corrélations et empêcher un double paiement lors des retries.

- Ne jamais enregistrer de numéro de carte ou exposer de clé ; vérifier la signature si des webhooks sont utilisés.

- Clarifier la sémantique exacte du succès Stripe et les contrats manquants avant implémentation ; ne pas confondre autorisation et encaissement.

- Faire expliquer la séparation provider/métier et tester refus, indisponibilité et répétition d’une même demande.
