# Spring Cloud Gateway — Consignes locales IA

Complète les instructions `AGENTS.md` de la racine. Référence : [documentation](../../docs/architecture-technique.md).

- Spring Boot : routage, CORS, JWT, corrélation et transport de suivi retenu. Aucune logique métier de commande/paiement.

- Keycloak gère les identités ; chaque service valide également les JWT. Lire `infra/keycloak/README.md` et les contrats concernés.

- Demander versions compatibles, routes et paramètres OIDC manquants avant de configurer. Vérifier la documentation officielle pour les versions réellement choisies.

- Ne pas ouvrir globalement CORS ou désactiver la sécurité pour contourner un défaut de configuration.

- Verifier absence de token, token invalide, droits insuffisants, routage et propagation des corrélations sans journaliser les tokens.

- Faire expliquer le parcours JWT et pourquoi la validation ne se limite pas à la gateway.
