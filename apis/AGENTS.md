# Contrats interservices — Consignes locales IA

Complète les instructions `AGENTS.md` de la racine. Référence : [documentation](../docs/qualite-exploitation.md).

- OpenAPI dans `openapi/`, AsyncAPI dans `asyncapi/`, schémas JSON et exemples dans `events/`. Lire les README de ces dossiers.

- Identifier producteurs, consommateurs, champs, erreurs et règles de compatibilité avant une modification de contrat.

- Enveloppe obligatoire : `eventId`, `eventType`, `eventVersion`, `correlationId`, `orderId`, `occurredAt`.

- Demander les noms d’exchanges/routing keys, types et conventions non décidés lorsqu’ils conditionnent la tâche ; présenter tout exemple proposé comme une proposition.

- Verifier compatibilité Jakarta EE/.NET/Spring et cohérence schémas/exemples. Ne pas déclarer une validation de contrat sans validateur exécuté.

- Faire expliquer commande versus événement, versionnement et réaction aux doublons.
