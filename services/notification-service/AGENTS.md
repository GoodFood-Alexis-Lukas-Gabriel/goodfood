# Notification Service — Consignes locales IA

Complète les instructions `AGENTS.md` de la racine. Référence : [documentation](../../docs/cadrage-poc.md).

- Spring Boot, consumer RabbitMQ, email Mailjet et provider local simulé ; bonus métier limité.

- Lire le point de vigilance du cadrage : ce service doit aussi contribuer à la preuve d’exécution des trois technologies.

- Ne pas ajouter SMS ou push. Demander l’événement déclencheur et le contrat s’ils ne sont pas encore définis.

- Ne pas bloquer le parcours commande/livraison sur la disponibilité de Mailjet ; ne pas envoyer de vrais emails sans demande qui l’autorise.

- Tester le consumer avec le provider simulé, les doublons et l’indisponibilité ; faire expliquer le découplage et l’idempotence.
