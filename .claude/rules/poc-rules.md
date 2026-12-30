# Règles du POC à ne jamais casser

Ces règles résument `docs/cadrage-poc.md` et `docs/architecture-technique.md`, qui font foi en cas d'écart.

- Monorepo découpé par service, pas par langage. Le cœur : Catalog, Order, Saga, Payment et Delivery, une appli web React et une appli mobile pour le livreur. Notification (Mailjet) est un bonus. Ne pas réintroduire un service exclu du POC.
- Technologies : Spring Boot, Python (Django) et ASP.NET Core ; Python remplace Jakarta EE (décision D-09 de `docs/livret-scrum.md`). La répartition des services entre elles est la décision D-01 de `docs/livret-scrum.md`.
- Keycloak gère les identités. La gateway et chaque service valident le JWT, puis le service vérifie le rôle et l'accès à la ressource ; la gateway ne vérifie un rôle que pour les missions du livreur. Une seule route d'API se passe de JWT, celle des webhooks Stripe, protégée par leur signature (`docs/architecture-technique.md` §2). Ne jamais ouvrir CORS à tous ni désactiver la sécurité pour contourner un problème, et ne jamais écrire un token dans les logs.
- RabbitMQ transporte les commandes et les événements de la Saga. Les consommateurs sont idempotents, les retries sont bornés et les messages non traitables sont mis de côté. Enveloppe des messages : `eventId`, `eventType`, `eventVersion`, `correlationId`, `orderId`, `occurredAt`. Les contrats sont versionnés dans `apis/`.
- Une base par service : PostgreSQL, et MongoDB pour Delivery. Aucun service n'accède à la base d'un autre, Saga comprise.
- Paiement : Stripe en mode Sandbox/Test et un Mock déterministe. Ne jamais stocker de numéro de carte.
- Aucun secret, JWT ou donnée sensible dans Git, dans les exemples ou dans les logs partagés.
- Minikube, Helm, l'observabilité et la démonstration du HPA font partie du POC, sans cloud. Avant une commande qui modifie le cluster, vérifier le contexte Kubernetes et le namespace visés.
- Deux solutions CI/CD et deux solutions techniques doivent être expérimentées et comparées. Une dispense demande une validation écrite.
