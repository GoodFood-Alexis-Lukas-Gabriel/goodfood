# order-service

Panier minimal, création de commande, statut (PostgreSQL). Stack : **ASP.NET Core, .NET 10**
(décisions D-01 et D-16 du [livret Scrum](../../docs/livret-scrum.md)), responsable : Alexis.

## Organisation

```text
order-service/
├── OrderService.slnx            solution (détectée par la CI)
├── global.json                  version du SDK .NET, lue aussi par la CI
├── dotnet-tools.json            outil dotnet-ef, version figée
├── env.example                  modèle de configuration locale
├── Dockerfile, .dockerignore    image du service (contexte de build : ce dossier)
├── src/OrderService/
│   ├── Api/                     routes, création d'une commande, sécurité du document OpenAPI
│   ├── Auth/                    validation des JWT Keycloak, rôles, accès aux commandes
│   ├── Catalog/                 lecture de la carte dans Catalog Service
│   ├── Messaging/               RabbitMQ : outbox, publication, consommation, retries, DLQ
│   ├── Observability/           métriques OpenTelemetry au format Prometheus
│   ├── Domain/                  Order, OrderItem, OrderStatus, règles d'une commande
│   └── Data/                    DbContext, migrations EF Core, outbox et inbox
└── tests/OrderService.Tests/    tests xUnit (unitaires, API, contrats, intégration PostgreSQL et RabbitMQ)
```

Le contrat OpenAPI est hors du module, dans
[`apis/openapi/order-service.v1.json`](../../apis/openapi/order-service.v1.json).

## Modèle

| Élément | Contenu |
|---|---|
| `Order` | Client (claim `sub` de Keycloak), restaurant et son nom, adresse de retrait (celle du restaurant), adresse de livraison, statut, montant total TTC en euros, date de création (UTC), lignes |
| `OrderItem` | Article de la carte (`MenuItemId` de Catalog), **libellé et prix unitaire copiés au moment de la commande**, quantité |
| Idempotence | Clé `Idempotency-Key` envoyée à la création et empreinte du panier (SHA-256) ; unique par client |
| `OrderStatus` | `PENDING_PAYMENT`, `PAID`, `DELIVERY_PENDING`, `IN_DELIVERY`, `DELIVERED`, `CANCELLED` |

Les identifiants du restaurant et de l'article viennent de Catalog Service : ce sont des
références, sans clé étrangère, car chaque service a sa propre base.

Le libellé, le prix, le nom du restaurant et les deux adresses sont figés : si la carte change
après la commande, la commande garde ce que le client a vu. Les adresses voyagent dans
`OrderPlaced`, pour que la Saga crée la livraison sans lire la base d'Order (décision D-22). Aucune propriété n'a de setter public, et une commande ne se crée que par
`Order.Place`.

### Règles

`Order.Place` refuse la commande (`OrderRuleException`, avec la raison) si :

- elle est **vide**, ou a plus de 50 lignes ;
- le client ou le restaurant manque ;
- une ligne n'a pas d'article ou de libellé, ou un libellé de plus de 120 caractères ;
- une quantité est hors de 1 à 20 ;
- un prix unitaire n'est pas positif, ou a plus de deux décimales : `numeric(10,2)` l'arrondirait
  sans le dire ;
- le même article apparaît sur deux lignes : le panier regroupe les quantités ;
- le client envoie le total qu'il a vu et il diffère du total calculé ;
- l'adresse de livraison manque, ou n'a pas de rue, de code postal (4 à 10 caractères), de ville,
  ou de pays parmi `FR`, `BE` et `LU` (les pays de la franchise) ;
- le restaurant lu dans Catalog n'a pas de nom, de rue ou de ville.

Les adresses sont nettoyées avant d'être figées : espaces retirés, champ facultatif vide
remplacé par une absence, pays en majuscules.

Le **total** est calculé par le service (somme de prix unitaire × quantité, en `decimal`), jamais
repris du client. `HasConsistentTotal()` vérifie, après relecture, qu'il est toujours la somme
des lignes.

Les bornes (20 par ligne, 50 lignes) sont des choix du POC, dans `Domain/OrderRules.cs`
(`OrderLimits`). Elles évitent les commandes absurdes et garantissent que le total tient dans sa
colonne.

La base refuse aussi ce que le domaine refuse et qu'elle peut vérifier seule :
- un statut inconnu ;
- un total, un prix ou une quantité hors bornes ;
- deux fois le même article dans une commande ;
- une ligne sans commande ;
- un pays de livraison hors `FR`, `BE` et `LU`.

Supprimer une commande supprime ses lignes. Qu'une commande ait au moins une ligne n'est vérifié
que par le domaine : PostgreSQL ne sait pas l'exprimer sans trigger.

### Statuts

Le statut est stocké en clair (`PENDING_PAYMENT`…). `OrderStatusCodes` est le seul endroit qui
définit ces codes : la contrainte de la base est générée à partir de lui.

Une commande naît en `PENDING_PAYMENT`. La Saga la fait ensuite changer de statut par
RabbitMQ (voir [Messages](#messages-rabbitmq)) :
- `CancelOrder` passe en `CANCELLED` une commande pas encore livrée ;
- `CompleteOrder` passe en `DELIVERED` une commande non annulée.

Une demande déjà appliquée est sans effet, et une demande impossible part en DLQ (décision D-21).

Order pose lui-même `PAID`, `DELIVERY_PENDING` et `IN_DELIVERY` en suivant les événements de
Payment et de Delivery (D-25). Ces événements viennent de deux services et peuvent arriver dans le
désordre : le statut ne fait qu'avancer (`Order.AdvanceTo`). Un événement en retard, ou reçu après
`CANCELLED` ou `DELIVERED`, est ignoré et tracé (log d'avertissement, métrique `outcome=ignored`) ;
un événement peut sauter une étape (`DeliveryPickedUp` reçu avant `DeliveryCreated`).

## Messages RabbitMQ

Contrats : [`apis/asyncapi/order-service.v1.yaml`](../../apis/asyncapi/order-service.v1.yaml) et
les schémas de [`apis/events/`](../../apis/events), décidés dans GF-70 (D-19). Le code est dans
`src/OrderService/Messaging/` et suit la décision D-20.

| Message | Sens | Exchange, routing key | Effet |
|---|---|---|---|
| `OrderPlaced` | publié | `goodfood.events`, `order.placed` | Commande créée, avec ses adresses : la Saga lance le paiement |
| `CancelOrder` | reçu (file `order-service.commands`) | `goodfood.commands`, `order.cancel` | Commande annulée |
| `CompleteOrder` | reçu (même file) | `goodfood.commands`, `order.complete` | Commande livrée |
| `PaymentAuthorized` | reçu (file `order-service.events`) | `goodfood.events`, `payment.authorized` | Commande `PAID` |
| `DeliveryCreated` | reçu (même file) | `goodfood.events`, `delivery.created` | Commande `DELIVERY_PENDING` |
| `DeliveryPickedUp` | reçu (même file) | `goodfood.events`, `delivery.picked-up` | Commande `IN_DELIVERY` |

Chaque file a son consommateur, sa file `.retry` et sa DLQ (`RabbitMqTopology.ConsumedQueues`).
Le contrat prévoit aussi une chose **pas encore codée** : publier `OrderCancelled` quand une
commande est annulée (pour Notification, D-26).

- **Enveloppe** : `eventId`, `eventType`, `eventVersion`, `correlationId`, `orderId`,
  `occurredAt`, `payload`, recopiés dans les propriétés AMQP (`message_id`, `type`,
  `correlation_id`). Le `correlationId` de `OrderPlaced` est l'en-tête `X-Correlation-Id` de
  `POST /orders` ; sans cet en-tête, le service en crée un.
- **Outbox** : `OrderPlaced` est écrit dans la table `outbox_messages`, dans la même transaction
  que la commande. Une tâche de fond le publie, attend la confirmation du broker, puis le marque
  publié. Si RabbitMQ est arrêté, la commande est quand même créée et son message part au retour
  du broker. Avec plusieurs pods, `FOR UPDATE SKIP LOCKED` empêche deux pods de publier le même
  message. Un doublon reste possible si un pod tombe entre la confirmation et le marquage.
- **Idempotence** : chaque message reçu est enregistré dans `processed_messages` (clé : `eventId`),
  dans la même transaction que le changement de statut. Un message revu, doublon ou redelivery,
  est reconnu et ignoré.
- **Erreurs** :
  - un message non traitable part tout de suite dans la DLQ de sa file (`order-service.commands.dlq`
    ou `order-service.events.dlq`), avec la raison dans l'en-tête `x-error` : JSON illisible, type
    ou version inconnus, commande inconnue, transition impossible, champ obligatoire absent ;
  - une erreur passagère (base injoignable…) renvoie le message dans la file `.retry` de sa file,
    qui le rend à la file après `RabbitMq__RetryDelayMilliseconds` (5 s par défaut) ; après
    `RabbitMq__MaxRetries` nouveaux essais (3 par défaut), il part en DLQ, avec `x-retry-count`.
- **Accusés manuels** : un message n'est retiré de la file qu'une fois traité, recopié dans
  `.retry` ou recopié dans `.dlq` (copie confirmée par le broker).
- **Coupure de RabbitMQ** : l'écoute des deux files et l'envoi réessaient toutes les
  `RabbitMq__ReconnectDelayMilliseconds` (5 s par défaut) et reprennent au retour du broker, sans
  redémarrer le service (GF-115). Le journal le dit : « Consommation de … interrompue », puis
  « démarrée ».
- Sans broker (`RabbitMq__Enabled=false`), le service démarre, et les messages restent dans
  l'outbox. `/health/ready` ne dépend pas de RabbitMQ.

## API

| Route | Accès | Réponse |
|---|---|---|
| `POST /orders` | JWT, rôle `CUSTOMER` | `201` et la commande (en-tête `Location`) ; `200` si la même clé d'idempotence a déjà créé cette commande |
| `GET /orders/{orderId}` | JWT, `CUSTOMER` (ses commandes) ou `ADMIN` | La commande et son statut ; `403` pour la commande d'un autre client, `404` si elle n'existe pas |
| `GET /customers/{customerId}/orders` | JWT, `CUSTOMER` (lui-même) ou `ADMIN` | Ses 50 dernières commandes, les plus récentes d'abord ; `403` pour un autre client |
| `GET /health/live`, `GET /health/ready` | anonyme | `200` si le processus répond, si la base répond |

Les accès suivent la décision D-18 du livret. Le client est toujours celui du jeton (claim
`sub`), jamais une valeur du corps de la requête. `customerId` est cet identifiant Keycloak.

### Créer une commande

```http
POST /orders
Authorization: Bearer <jeton>
Idempotency-Key: <uuid choisi par le client>

{
  "restaurantId": "…",
  "items": [ { "menuItemId": "…", "quantity": 2 } ],
  "expectedTotal": 23.80,
  "deliveryAddress": { "street": "8 place du Théâtre", "postalCode": "59800", "city": "Lille", "country": "FR", "instructions": "3e étage" }
}
```

- `menuItemId` est l'`id` d'une ligne de la carte renvoyée par Catalog.
- Le libellé et le prix ne sont **pas** envoyés. Order lit le restaurant puis sa carte dans
  Catalog (`GET /restaurants/{id}`, puis `GET /restaurants/{id}/menu`) avec le jeton du client,
  et fige le libellé, le prix, le nom et l'adresse du restaurant (décision D-17). Un prix modifié
  dans le navigateur n'a donc aucun effet.
- `deliveryAddress` est obligatoire ; `instructions` est facultatif (200 caractères au plus).
  Une adresse absente est refusée avant tout appel à Catalog.
- `expectedTotal` (facultatif) est le total affiché au client. S'il diffère du total calculé, par
  exemple parce qu'un prix a changé depuis l'affichage, la commande est refusée.
- `Idempotency-Key` (facultatif, recommandé) : une clé par panier, par exemple un UUID, gardée tant
  que ce panier n'a pas donné de commande, même si la page est quittée ou rechargée. Une requête
  renvoyée avec la même clé, après une coupure réseau ou un double clic, renvoie la commande déjà
  créée (`200`) sans en créer une deuxième. La même clé avec un autre panier ou une autre adresse
  renvoie `409`, avec l'`orderId` existant. Une clé vaut pour un client.

Erreurs, toutes en `application/problem+json` :

| Statut | Cas |
|---|---|
| `400` | Corps illisible, par exemple une quantité écrite en texte |
| `422` | Commande refusée. Le champ `code` donne la raison : `EmptyOrder`, `UnknownRestaurant`, `UnknownMenuItem` (absent de la carte, ou d'un autre restaurant), `UnavailableMenuItem`, `InvalidQuantity`, `DuplicateMenuItem`, `TotalMismatch`, `MissingDeliveryAddress`, `InvalidDeliveryAddress`, `InvalidPickupAddress` (adresse du restaurant incomplète dans Catalog), `InvalidIdempotencyKey`… |
| `409` | Clé d'idempotence déjà utilisée pour un autre panier |
| `503` | Catalog injoignable, en erreur ou plus lent que `Catalog__TimeoutSeconds` : rien n'est créé, la requête peut être renvoyée avec la même clé |

Créer une commande dépend de Catalog en direct (limite DL-13). Lire une commande n'en dépend
pas, et `/health/ready` non plus.

### Gateway

La gateway (GF-28) doit transmettre au service `/orders/**` **et** `/customers/*/orders`, avec
le chemin tel quel. Order joint Catalog directement (`Catalog__BaseUrl`), sans passer par la
gateway.

### Contrat OpenAPI

Comme pour Catalog : `OpenApiContractTests` compare le document généré au contrat versionné. Après
un changement voulu de l'API, régénérer le contrat avec `UPDATE_OPENAPI_CONTRACT=1 dotnet test`,
puis relire son diff dans la PR. Le document n'est servi en direct (`/openapi/v1.json`) qu'en
environnement Development.

## Commandes

Depuis ce dossier, avec le SDK .NET 10 :

```bash
dotnet restore
dotnet build -c Release
dotnet test -c Release                                  # tous les tests (Docker requis)
dotnet test -c Release --filter "Category!=Integration"  # sans Docker

# Base locale : définir les variables d'env.example, puis
dotnet run --project src/OrderService -- migrate         # applique les migrations et s'arrête
dotnet run --project src/OrderService                    # API (Keycloak, Catalog et RabbitMQ requis)

# Après un changement voulu de l'API : régénérer le contrat, puis relire son diff
UPDATE_OPENAPI_CONTRACT=1 dotnet test -c Release

# Après un changement du modèle
dotnet tool restore
dotnet ef migrations add <Nom> --project src/OrderService --output-dir Data/Migrations
```

Le service n'applique **pas** les migrations à son démarrage : avec plusieurs pods (HPA),
chaque réplique le ferait. Le Job de migration du chart lance `migrate` une seule fois.

Sur une base vierge, le premier `migrate` journalise un `fail:` d'EF Core sur
`SELECT … FROM "__EFMigrationsHistory"`, parce que la table n'existe pas encore. EF Core la crée
ensuite, et les migrations sont appliquées. Catalog fait de même ; le second lancement est propre.

## Métriques

Comme Catalog (décision D-15) : OpenTelemetry au format Prometheus, sur `/metrics`, **seulement
sur le port de gestion** (8081, `Metrics__Port`). Sur le port de l'API (8080), `/metrics` répond
`404`. En plus des compteurs HTTP, Kestrel et runtime de .NET, Order publie ses propres compteurs :

| Métrique Prometheus | Sens |
|---|---|
| `goodfood_orders_placed_total` | Commandes créées |
| `goodfood_messages_published_total{event_type}` | Messages publiés par l'outbox |
| `goodfood_messages_handled_total{event_type, outcome}` | Messages reçus, par issue : `applied`, `already_done`, `ignored` (événement en retard), `retried`, `dead_lettered` |

## Conteneur

```bash
docker build -t order-service .
docker run --rm -e ConnectionStrings__Orders=... order-service migrate          # migrations
docker run -p 8080:8080 -p 8081:8081 -e ConnectionStrings__Orders=... \
  -e Auth__Authority=... -e Auth__RequireHttpsMetadata=false \
  -e Catalog__BaseUrl=... -e RabbitMq__Uri=... order-service                     # API
```

Même image que Catalog : `aspnet:10.0-noble-chiseled`, utilisateur non-root (UID 1654), runtime
10.0.16 ou plus, système de fichiers en lecture seule avec `/tmp` inscriptible. Au démarrage,
ASP.NET Core signale que ses clés de protection des données ne sont pas conservées
(`DataProtection`) : elles ne servent qu'aux cookies et aux formulaires, que l'API n'utilise pas.

## Déploiement

Le sous-chart [`infra/helm/charts/order-service`](../../infra/helm/charts/order-service)
déploie le service :
- les sondes `startup`, `liveness` (`/health/live`) et `readiness` (`/health/ready`) ;
- les ressources nécessaires au HPA ;
- un conteneur durci ;
- un **Job de migration** avant chaque installation ou mise à jour.

Il demande deux Secrets, créés par [`infra/data`](../../infra/data/README.md) :
- `order-db`, avec la chaîne de connexion PostgreSQL ;
- `order-rabbitmq`, avec l'adresse `amqp://` du broker.

L'adresse de Catalog (`catalog.baseUrl`) est celle du Service Kubernetes de Catalog.

## Tests

| Groupe | Ce qu'il vérifie | Besoin |
|---|---|---|
| Unitaires | Calcul du total, prix et libellé figés, adresses figées et nettoyées, adresse absente, incomplète ou hors franchise, commande vide, bornes, doublons, total vu par le client, codes des statuts, transitions, rôles Keycloak, configuration de l'authentification | — |
| API et autorisations | Prix, libellés, nom et adresse du restaurant lus dans Catalog (faux Catalog en mémoire), adresses dans la réponse et dans `OrderPlaced`, prix du navigateur ignoré, jeton et `X-Correlation-Id` transmis à Catalog, refus `422`, Catalog en panne (`503`), idempotence, outbox écrite avec la commande, `401` sans jeton, `403` selon le rôle et entre clients, liste d'un client, jeton absent des logs, métriques sur le seul port de gestion | — |
| Contrat | Le document OpenAPI généré est identique à celui de `apis/openapi/` | — |
| Contrats des messages (`EventContractTests`) | Tous les exemples de `apis/events/` respectent leurs schémas, et chaque schéma de message a son exemple ; le `OrderPlaced` produit par Order aussi ; une enveloppe incomplète est refusée | — |
| Intégration (`Category=Integration`) | Migrations sur base vierge, relecture d'une commande, de ses lignes et de ses adresses, contraintes de la base, suppression en cascade, API sur la vraie base, 8 requêtes simultanées avec la même clé qui ne créent qu'une commande | Docker (Testcontainers, `postgres:17-alpine`) |
| Messages (`MessagingTests`, `Category=Integration`) | `OrderPlaced` publié avec son enveloppe et sa corrélation ; `CancelOrder` et `CompleteOrder` appliqués ; `PaymentAuthorized`, `DeliveryCreated`, `DeliveryPickedUp` suivis jusqu'à la livraison, événement en retard ou après annulation ignoré, événement incomplet en DLQ ; doublon traité une fois ; message revu après un crash avant l'accusé, non réappliqué ; DLQ pour un message illisible, une commande inconnue, une version inconnue, une transition impossible ; DLQ après 3 nouveaux essais | Docker (PostgreSQL et `rabbitmq:4-management-alpine`) |
| Coupure (`ReconnectionTests`, `Category=Integration`) | RabbitMQ arrêté puis relancé, au repos ou pendant le traitement de messages : `OrderPlaced` resté dans l'outbox envoyé, les deux files écoutées de nouveau | Docker (PostgreSQL et `rabbitmq:4-management-alpine`) |

## Suite

- À vérifier avec Keycloak (GF-30), la gateway (GF-28) et React : un vrai jeton du realm
  `goodfood` porte `sub` et ses rôles, et Catalog accepte le jeton qu'Order lui transmet.
- Publier `OrderCancelled` (D-26).
- Vérifier le déploiement dans Minikube avec `infra/minikube/deploy-goodfood.sh` (GF-65), qui crée les Secrets `order-db` et `order-rabbitmq`.
