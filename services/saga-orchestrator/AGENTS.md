# Saga Orchestrator — Consignes locales IA

Complète les instructions `AGENTS.md` de la racine. Référence : [documentation](../../docs/plan-realisation.md).

- Coordination RabbitMQ et état persistant PostgreSQL ; section 2.4 du plan. Stack encore à attribuer.

- Flux prévu : `OrderPlaced` → `InitiatePayment` → `PaymentAuthorized` → `CreateDelivery` → `DeliveryCreated` → `DeliveryCompleted` → `CompleteOrder`.

- Paiement refusé : `CancelOrder`. Indisponibilité : retries bornés. Échec persistant de création de livraison : `MANUAL_INTERVENTION`.

- Demander les paramètres de retry/timeout et transitions non définies lorsqu’ils sont nécessaires. Ne pas ajouter silencieusement de remboursement ou autre compensation absente du périmètre.

- Aucun accès aux bases des autres services. Faire modéliser les transitions avant de coder leur traitement.

- Verifier doublons, reprise après redémarrage et absence de double paiement/livraison. Faire expliquer les limites de cohérence du système distribué.
