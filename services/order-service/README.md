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
├── src/OrderService/
│   ├── Api/                     routes, création d'une commande, sécurité du document OpenAPI
│   ├── Auth/                    validation des JWT Keycloak, rôles, accès aux commandes
│   ├── Catalog/                 lecture de la carte dans Catalog Service
│   ├── Domain/                  Order, OrderItem, OrderStatus, règles d'une commande
│   └── Data/                    DbContext, migrations EF Core (Data/Migrations)
└── tests/OrderService.Tests/    tests xUnit (unitaires, API, contrat, intégration PostgreSQL)
```

Le contrat OpenAPI est hors du module, dans
[`apis/openapi/order-service.v1.json`](../../apis/openapi/order-service.v1.json).

## Modèle

| Élément | Contenu |
|---|---|
| `Order` | Client (claim `sub` de Keycloak), restaurant, statut, montant total TTC en euros, date de création (UTC), lignes |
| `OrderItem` | Article de la carte (`MenuItemId` de Catalog), **libellé et prix unitaire copiés au moment de la commande**, quantité |
| Idempotence | Clé `Idempotency-Key` envoyée à la création et empreinte du panier (SHA-256) ; unique par client |
| `OrderStatus` | `PENDING_PAYMENT`, `PAID`, `DELIVERY_PENDING`, `IN_DELIVERY`, `DELIVERED`, `CANCELLED` |

Les identifiants du restaurant et de l'article viennent de Catalog Service : ce sont des
références, sans clé étrangère, car chaque service a sa propre base.

Le libellé et le prix sont figés : si la carte change après la commande, la commande garde ce
que le client a vu. Aucune propriété n'a de setter public, et une commande ne se crée que par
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
- le client envoie le total qu'il a vu et il diffère du total calculé.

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
- une ligne sans commande.

Supprimer une commande supprime ses lignes. Qu'une commande ait au moins une ligne n'est vérifié
que par le domaine : PostgreSQL ne sait pas l'exprimer sans trigger.

### Statuts

Le statut est stocké en clair (`PENDING_PAYMENT`…). `OrderStatusCodes` est le seul endroit qui
définit ces codes : la contrainte de la base est générée à partir de lui.

Une commande naît en `PENDING_PAYMENT`. Les changements de statut arrivent avec GF-39 : ils
suivront la machine d'état de la Saga (GF-41).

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

{ "restaurantId": "…", "items": [ { "menuItemId": "…", "quantity": 2 } ], "expectedTotal": 23.80 }
```

- `menuItemId` est l'`id` d'une ligne de la carte renvoyée par Catalog.
- Le libellé et le prix ne sont **pas** envoyés. Order lit la carte du restaurant dans Catalog
  (`GET /restaurants/{id}/menu`) avec le jeton du client, puis fige le libellé et le prix
  (décision D-17). Un prix modifié dans le navigateur n'a donc aucun effet.
- `expectedTotal` (facultatif) est le total affiché au client. S'il diffère du total calculé, par
  exemple parce qu'un prix a changé depuis l'affichage, la commande est refusée.
- `Idempotency-Key` (facultatif, recommandé) : une clé par validation de panier, par exemple un
  UUID. Une requête renvoyée avec la même clé, après une coupure réseau ou un double clic,
  renvoie la commande déjà créée (`200`) sans en créer une deuxième. La même clé avec un autre
  panier renvoie `409`, avec l'`orderId` existant. Une clé vaut pour un client.

Erreurs, toutes en `application/problem+json` :

| Statut | Cas |
|---|---|
| `400` | Corps illisible, par exemple une quantité écrite en texte |
| `422` | Commande refusée. Le champ `code` donne la raison : `EmptyOrder`, `UnknownRestaurant`, `UnknownMenuItem` (absent de la carte, ou d'un autre restaurant), `UnavailableMenuItem`, `InvalidQuantity`, `DuplicateMenuItem`, `TotalMismatch`, `InvalidIdempotencyKey`… |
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
dotnet run --project src/OrderService                    # API (Keycloak et Catalog requis)

# Après un changement voulu de l'API : régénérer le contrat, puis relire son diff
UPDATE_OPENAPI_CONTRACT=1 dotnet test -c Release

# Après un changement du modèle
dotnet tool restore
dotnet ef migrations add <Nom> --project src/OrderService --output-dir Data/Migrations
```

Le service n'applique **pas** les migrations à son démarrage : avec plusieurs pods (HPA),
chaque réplique le ferait. Le déploiement lancera `migrate` une seule fois, comme pour Catalog
(GF-40). Les sondes `/health/live` et `/health/ready` existent déjà.

## Tests

| Groupe | Ce qu'il vérifie | Besoin |
|---|---|---|
| Unitaires | Total, prix et libellé figés, commande vide, bornes, doublons, total vu par le client, codes des statuts, rôles Keycloak, configuration de l'authentification | — |
| API | Prix et libellés lus dans Catalog (faux Catalog en mémoire), prix du navigateur ignoré, jeton et `X-Correlation-Id` transmis à Catalog, refus `422`, Catalog en panne (`503`), idempotence, rôles, cloisonnement entre clients, liste d'un client, jeton absent des logs | — |
| Contrat | Le document OpenAPI généré est identique à celui de `apis/openapi/` | — |
| Intégration (`Category=Integration`) | Migrations sur base vierge, relecture d'une commande et de ses lignes, contraintes de la base, suppression en cascade, API sur la vraie base, 8 requêtes simultanées avec la même clé qui ne créent qu'une commande | Docker (Testcontainers, `postgres:17-alpine`) |

## Suite

- À vérifier avec Keycloak (GF-30), la gateway (GF-28) et React : un vrai jeton du realm
  `goodfood` porte `sub` et ses rôles, et Catalog accepte le jeton qu'Order lui transmet.
- GF-39 : `OrderPlaced`, `CancelOrder`, `CompleteOrder` et les changements de statut.
- GF-40 : Dockerfile, métriques, chart Helm.
