# infra/helm

Charts Helm (umbrella + sous-charts par service).

> Squelette créé pour le POC (cf. [organisation du repository](../../docs/architecture-technique.md#7-organisation-du-repository)). À compléter par l'équipe.

## Sous-charts

| Chart | Service | Ticket |
|---|---|---|
| [`charts/catalog-service`](charts/catalog-service) | Catalog Service (ASP.NET Core) | GF-36 |
| [`charts/order-service`](charts/order-service) | Order Service (ASP.NET Core) | GF-40 |
| [`charts/payment-service`](charts/payment-service) | Payment Service (Django) | GF-49 |
| [`charts/delivery-service`](charts/delivery-service) | Delivery Service (Django) | GF-55 |
| [`charts/keycloak`](charts/keycloak) | Keycloak, le serveur de connexion ([infra/keycloak](../keycloak/README.md)) | GF-30 |
| [`charts/spring-cloud-gateway`](charts/spring-cloud-gateway) | Gateway (Spring Boot) | GF-29 |
| [`charts/notification-service`](charts/notification-service) | Notification Service (Spring Boot), un bonus | GF-63 |
| [`charts/saga-orchestrator`](charts/saga-orchestrator) | Saga (ASP.NET Core) | GF-44 |
| [`charts/customer-web`](charts/customer-web) | Le [site client](../../apps/customer-web/README.md) (React, servi par nginx) | GF-57 |

Le chart umbrella (`Chart.yaml` de ce dossier, GF-65) installe tous les sous-charts de `charts/`.
`infra/minikube/deploy-goodfood.sh` le déploie, avec les bases, RabbitMQ, Redis et les Secrets
(`infra/data`) : voir [infra/minikube/README.md](../minikube/README.md).

### catalog-service

Prérequis : un Secret qui contient la chaîne de connexion PostgreSQL, créé avec la base par
[`infra/data`](../data/README.md#les-bases-postgresql).
Son nom et sa clé sont dans `database.existingSecret` et `database.connectionStringKey`
(par défaut `catalog-db` et `connection-string`). Sans valeur, le rendu échoue avec un message
explicite.

Facultatif : le Secret `catalog-redis` (`redis.existingSecret`), avec l'adresse du cache, créé avec Redis par
[`infra/data`](../data/README.md#redis-le-cache-de-catalog). S'il n'existe pas, Catalog démarre et marche sans
Redis. Pour s'en passer exprès, donner le nom d'un Secret qui n'existe pas : ajouter
`--set catalog-service.redis.existingSecret=aucun` à la commande du [déploiement](../minikube/README.md#déployer).

Le chart déploie :

- un `Deployment` : sondes `startup`, `liveness` (`/health/live`) et `readiness`
  (`/health/ready`), requêtes et limites de ressources (nécessaires au HPA), conteneur
  non-root en lecture seule ;
- un `HorizontalPodAutoscaler`, qui règle seul le nombre de copies d'après le processeur (décision D-50
  du [livret](../../docs/livret-scrum.md)). Ses valeurs sont sous `autoscaling` ; `replicaCount` n'existe
  plus. Pour figer le nombre de copies : le même minimum et maximum ;
- un `Service` qui n'expose que le port de l'API (8080) ; le port de gestion (8081, `/metrics`)
  n'est lu que par Prometheus, sur le pod (annotations `prometheus.io/*`) ;
- un `Job` de migration (hook `pre-install,pre-upgrade`) qui lance `migrate` une seule fois
  avant les pods : migrations EF Core et seed idempotent. `migration.enabled: false` le retire.

```bash
helm lint --strict charts/catalog-service
helm template catalog charts/catalog-service
```

### order-service

Même structure que `catalog-service` : `Deployment` (sondes, ressources, conteneur durci),
`Service` limité au port de l'API, et `Job` de migration en hook `pre-install,pre-upgrade`.

Prérequis, créés par [`infra/data`](../data/README.md) :
- le Secret `order-db` (`database.existingSecret`), avec la chaîne de connexion PostgreSQL ;
- le Secret `order-rabbitmq` (`rabbitmq.existingSecret`), avec l'adresse `amqp://` du broker.
  `rabbitmq.enabled: false` le rend inutile : le service démarre alors sans broker, et
  `OrderPlaced` attend dans l'outbox.

`catalog.baseUrl` est l'adresse du Service Kubernetes de Catalog (`http://catalog-service:8080/`
par défaut). L'umbrella la remplace par `http://goodfood-catalog-service:8080/` dans `values.yaml`.

```bash
helm lint --strict charts/order-service
helm template order charts/order-service
```

### spring-cloud-gateway

Même structure qu'`order-service`, sans base, sans RabbitMQ et sans `Job` de migration. La gateway ne lit
aucun Secret. Ce qui change :

- le nombre de copies se règle seul, comme pour `catalog-service` ;
- son `Service` s'appelle `spring-cloud-gateway`, sans le nom de la release devant :
  `deploy-goodfood.sh` le cherche sous ce nom. Il est du type `LoadBalancer`, le seul que
  [la commande qui ouvre GoodFood](../minikube/README.md#ouvrir-goodfood) sait ouvrir, et son port est
  celui de l'adresse publique ;
- l'adresse publique et celle du site en développement viennent de `global`, dans [`values.yaml`](values.yaml). Sans
  elles, le rendu s'arrête avec un message qui dit laquelle donner ;
- les adresses des services et du site se déduisent du nom de la release. Un service pas encore installé ne
  gêne pas : la gateway répond `503` à sa place.

```bash
helm lint --strict charts/spring-cloud-gateway
helm template goodfood .    # avec tous les autres : seul, il n'a pas les deux adresses
```

### notification-service

Un seul `Deployment`, sans `Service`, base ni `Job` : personne n'appelle ce service, il lit ses messages dans
RabbitMQ. Ce qui change par rapport aux autres :

- **un seul pod**, écrit dans le template, l'ancien arrêté avant le nouveau : il retient en mémoire les
  messages déjà traités (décision D-45 du [livret](../../docs/livret-scrum.md)) ;
- un seul port, 8081, pour les sondes et les métriques ;
- **on peut l'éteindre** : il est déclaré dans [`Chart.yaml`](Chart.yaml), avec `notification-service.enabled`
  ([comment](../minikube/README.md#éteindre-notification)).

Deux Secrets, créés hors Git :

- `notification-rabbitmq` (`rabbitmq.existingSecret`), l'adresse de RabbitMQ. Le chart
  [`infra/data`](../data/README.md) le crée, avec le compte du service ;
- `notification-mailjet` (`email.existingSecret`), lu seulement quand `email.provider` vaut `mailjet`. Par défaut,
  `mock` : aucun e-mail ne part. Comment le créer :
  [Envoyer de vrais e-mails](../minikube/README.md#envoyer-de-vrais-e-mails).

```bash
helm lint --strict charts/notification-service
helm template notification charts/notification-service
```

### saga-orchestrator

Même structure que `catalog-service` : `Deployment` (sondes, ressources, conteneur durci) et
`Job` de migration en hook `pre-install,pre-upgrade`. **Pas de `Service`** : la Saga n'a pas
d'API ; kubelet (sondes, port 8080) et Prometheus (`/metrics`, port 8081) joignent le pod.

Prérequis, créés hors Git :
- le Secret `saga-db` (`database.existingSecret`), avec la chaîne de connexion PostgreSQL ;
- le Secret `saga-rabbitmq` (`rabbitmq.existingSecret`), avec l'adresse `amqp://` du broker.
  `rabbitmq.enabled: false` le rend inutile : la Saga démarre alors sans broker, et ses
  commandes attendent dans l'outbox.

Le chart [`infra/data`](../data/README.md) les crée, avec la base `sagas` et le compte
RabbitMQ `saga-orchestrator`.

Les délais (`saga.stepTimeout`, `saga.maxAttempts`, `saga.deliveryTimeout`,
`saga.deadlineCheckInterval`) ne sont transmis que s'ils sont renseignés : vides, ce sont les
valeurs par défaut du service (`SagaTimeouts`) qui s'appliquent, sans copie dans le chart.

```bash
helm lint --strict charts/saga-orchestrator
helm template saga charts/saga-orchestrator
```

### customer-web

Un `Deployment` et un `Service`, sans base, `Job` ni Secret : nginx sert les fichiers du site. Ce qui change par
rapport aux services :

- **rien ne l'ouvre vers l'extérieur** : la gateway l'appelle, comme un service, et le montre à l'adresse publique
  (décision D-57 du [livret](../../docs/livret-scrum.md)) ;
- **aucune adresse à régler** : le site prend celle de la page ouverte dans le navigateur ;
- un seul pod, sans HPA : le navigateur garde les fichiers après la première visite ;
- pas d'annotation `prometheus.io/*` : le site ne publie pas de mesures. La gateway compte ses requêtes.

```bash
helm lint --strict charts/customer-web
helm template web charts/customer-web
```
