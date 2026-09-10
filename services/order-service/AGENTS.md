# Order Service — Consignes locales IA

Complète les instructions `AGENTS.md` de la racine. Référence : [documentation](../../docs/plan-realisation.md).

- Panier minimal, création et statut de commande ; PostgreSQL. Lire la section 2.3 du plan. Stack encore à attribuer.

- Verifier une commande non vide, le calcul du total et la conservation du snapshot des produits/prix. Ne pas faire confiance au montant fourni par le client.

- Identifier le client à partir du JWT et empêcher la consultation des commandes d’un autre client.

- Publier `OrderPlaced`, consommer `CancelOrder` et `CompleteOrder` ; expliquer et vérifier l’idempotence.

- Les statuts prévus sont `PENDING_PAYMENT`, `PAID`, `DELIVERY_PENDING`, `IN_DELIVERY`, `DELIVERED`, `CANCELLED`. Les messages intermédiaires nécessaires à leur synchronisation ne sont pas tous définis : demander avant d’inventer des transitions ou événements.

- Faire expliquer la différence entre statut de commande et état de Saga ; tester calculs, autorisations, doublons et transitions concernées.
