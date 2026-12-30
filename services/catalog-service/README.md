# catalog-service

Restaurants, produits, prix et disponibilités (PostgreSQL). Stack : **ASP.NET Core, .NET 10**.
Responsable : Alexis (décisions D-01 et D-12 du [livret Scrum](../../docs/livret-scrum.md)).

## Périmètre

Le catalogue du POC est volontairement minimal ([cadrage §3.1](../../docs/cadrage-poc.md)) :

- `Restaurant` : un restaurant de la franchise ;
- `Product` : un produit de référence, commun à toute la franchise, sans prix ;
- `MenuItem` : la carte d'un restaurant, c'est-à-dire un produit avec **son prix (TTC, en euros)
  et sa disponibilité dans ce restaurant**. Un produit apparaît au plus une fois par carte.

**Hors POC** ([cadrage §4](../../docs/cadrage-poc.md)) : *Restaurant Service* (gestion complète
des restaurants) et *Local Assortment Service* (assortiment propre à chaque restaurant).
Leur place est tenue par les données préchargées de ce service : `Restaurant` ne garde que le
nom et l'adresse, et `MenuItem` joue le rôle d'un assortiment local simplifié.

## Organisation

```text
catalog-service/
├── CatalogService.slnx          solution (détectée par la CI)
├── global.json                  version du SDK .NET, lue aussi par la CI
├── dotnet-tools.json            outil dotnet-ef, à la même version qu'EF Core
├── env.example                  modèle de configuration locale
├── Dockerfile, .dockerignore    image du service (contexte de build : ce dossier)
├── src/CatalogService/
│   ├── Api/                     routes, réponses, sécurité du document OpenAPI
│   ├── Auth/                    validation des JWT Keycloak, rôles
│   ├── Domain/                  Restaurant, Product, MenuItem, règles des lignes de commande
│   ├── Data/                    DbContext, seed, migrations EF Core (Data/Migrations), cache
│   └── Observability/           métriques OpenTelemetry au format Prometheus
└── tests/CatalogService.Tests/  tests xUnit (unitaires, API, contrat, intégration PostgreSQL)
```

Hors du module : le contrat OpenAPI,
[`apis/openapi/catalog-service.v1.json`](../../apis/openapi/catalog-service.v1.json), et le chart
Helm, [`infra/helm/charts/catalog-service`](../../infra/helm/charts/catalog-service).

Les migrations sont dans `src/CatalogService/Data/Migrations` et non dans un dossier
`migrations/` à la racine du module ([architecture §7](../../docs/architecture-technique.md)) :
EF Core compile les migrations avec le projet.

## Données de démonstration

`Data/CatalogSeedData.cs` définit 2 restaurants (Lille, Bruxelles), 6 produits et 10 lignes de carte.
Les prix varient selon le restaurant, et chaque carte contient un produit indisponible.
Les identifiants sont fixes : Order Service, le web et les tests peuvent s'y référer.

Le seed est **idempotent** : il ajoute les lignes manquantes (par identifiant), sans dupliquer
ni écraser les lignes existantes. EF Core l'appelle après chaque migration (`UseSeeding` /
`UseAsyncSeeding`), même s'il n'y avait rien à migrer. Sur une base vierge, une seule
commande crée le schéma et charge les données.

## Règles des lignes de commande

`Domain/OrderLineRules.cs` dit si une ligne de commande peut partir au paiement : l'article
doit exister, appartenir au restaurant de la commande, être disponible, et le prix vu par le
client doit être celui du catalogue. Sinon, la raison du refus est donnée (`UnknownItem`,
`OtherRestaurant`, `Unavailable`, `PriceChanged`). Ces règles répondent au risque APP-2 :
commande sur un prix ou une disponibilité périmés, ou prix modifié dans le navigateur.

Elles ne sont pas encore appelées : le branchement à la Saga attend les contrats RabbitMQ
(GF-70) et la confirmation de l'équipe (décision D-14 du livret Scrum).

## API

| Route | Accès | Réponse |
|---|---|---|
| `GET /restaurants` | JWT, rôle `CUSTOMER` ou `ADMIN` | Liste des restaurants |
| `GET /restaurants/{id}` | idem | Un restaurant, ou `404` |
| `GET /restaurants/{id}/menu` | idem | La carte : prix et disponibilité de chaque produit, ou `404` |
| `GET /health/live` | anonyme | `200` si le processus répond |
| `GET /health/ready` | anonyme | `200` si la base répond, sinon `503` |
| `GET /metrics` | anonyme, **port de gestion seulement** (8081) | Métriques au format Prometheus |

La gateway publie ces routes sous `/catalog/**` (GF-28). Un produit indisponible reste dans
la carte avec `isAvailable: false` : le client le voit mais ne peut pas le commander.

**Erreurs** : toutes au format `application/problem+json` (RFC 9457) : `401` sans jeton
valide, `403` sans rôle admis, `404` pour un restaurant inconnu ou un identifiant mal formé,
`500` sans détail interne.

**Jeton** : le service valide lui-même le JWT émis par Keycloak, sans faire confiance à la seule
gateway. Il vérifie la signature (clés publiées par le realm), l'émetteur et l'expiration. Les
rôles sont lus dans le claim `realm_access.roles` de Keycloak. L'audience (`aud`) n'est pas
vérifiée pour l'instant : limite DL-10 du [livret Scrum](../../docs/livret-scrum.md).

**Configuration** (voir `env.example`) : `Auth__Authority`, l'URL du realm `goodfood`, et
`Auth__RequireHttpsMetadata`. Un émetteur en HTTP est refusé au démarrage, sauf si
`Auth__RequireHttpsMetadata=false` est donné explicitement.

**Contrat** : un test compare le document OpenAPI produit par le code avec le fichier versionné
sous `apis/openapi/`. Si l'API change, ce test échoue jusqu'à ce que le contrat soit régénéré ;
le diff du contrat apparaît alors dans la PR pour être relu. Le document n'est servi en direct
(`/openapi/v1.json`) qu'en environnement Development.

## Cache

Les trois lectures (la liste des restaurants, un restaurant, sa carte) passent par
`HybridCache` (`Data/CatalogCache.cs`, décision D-54 du [livret Scrum](../../docs/livret-scrum.md),
GF-106). Quand cent clients ouvrent la même carte en même temps, une copie de Catalog ne lit la
base qu'une fois. Avec Redis, cette lecture sert aussi aux autres copies.

- **Adresse** : `ConnectionStrings__Redis`, prise telle quelle. Elle porte des délais courts
  (`connectTimeout`, `syncTimeout`), voir `env.example`. **Sans elle, Catalog marche sans Redis** :
  chaque copie garde alors les lectures dans sa propre mémoire. Au démarrage, le journal écrit
  `Cache Redis : oui` ou `non`, pour qu'une faute dans le nom de la variable se voie.
- **Durées** : une minute dans Redis, 5 s dans la mémoire de chaque copie. Rien dans Catalog ne
  modifie un prix aujourd'hui (seul le seed de `migrate` écrit). Un prix changé dans la base est donc
  servi au plus tard une minute après, et Order fige le prix qu'il lit (risque APP-2).
  Vider une entrée (`RemoveAsync`) ne vide que Redis et la mémoire de la copie qui le fait : les
  autres copies gardent l'ancien prix jusqu'à 5 s. Un code qui videra une entrée devra mettre cet
  appel dans un `try`, car il lève une erreur quand Redis est arrêté.
- **Redis en panne** : les lectures passent à la base, dans les délais de l'adresse
  (`BacklogPolicy.FailFast`), bien avant les 5 s qu'Order laisse à Catalog. `HybridCache` écrit
  alors une erreur dans le journal à chaque lecture, et la réponse part quand même. Redis n'est
  pas dans `/health/ready` : sa panne retirerait toutes les copies de Catalog d'un coup.
- **Annulation** : le `CancellationToken` de la requête n'est pas transmis à la lecture. Les
  requêtes qui attendent la même entrée attendent la lecture de la première, faite avec son
  `DbContext`. Si cette première requête était annulée, les autres recevraient l'erreur à sa place.

Essayer sur son poste :

```bash
docker run --rm -p 6379:6379 redis:8.12.2-alpine
# puis définir ConnectionStrings__Redis comme dans env.example
```

## Métriques

Le service publie les métriques d'OpenTelemetry au format Prometheus (décision D-15) :
requêtes HTTP (`http_server_request_duration_seconds`, avec la route, la méthode et le code de
réponse), connexions Kestrel et runtime .NET (mémoire, GC, threads). Les noms suivent les
conventions d'OpenTelemetry, communes aux autres stacks.

`/metrics` n'est servi que sur le **port de gestion** (8081, `Metrics__Port`), et le contrôle
porte sur le port local de la connexion. Le port de l'API (8080) est celui que la gateway publie
sous `/catalog/**` : `/metrics` y répond `404`. Prometheus lit le port de gestion directement
sur le pod, grâce aux annotations `prometheus.io/*` du chart.

L'exportateur Prometheus d'OpenTelemetry est encore en version bêta (`1.22.0-beta.1`).

## Conteneur

```bash
docker build -t catalog-service .
docker run --rm -e ConnectionStrings__Catalog=... catalog-service migrate        # migrations + seed
docker run -p 8080:8080 -p 8081:8081 -e ConnectionStrings__Catalog=... \
  -e Auth__Authority=... -e Auth__RequireHttpsMetadata=false catalog-service      # API
```

L'image d'exécution est `aspnet:10.0-noble-chiseled` : pas de shell ni de gestionnaire de
paquets, utilisateur non-root (UID 1654), runtime 10.0.16 ou plus. Le service fonctionne avec
un système de fichiers en lecture seule si `/tmp` reste inscriptible. Au démarrage, ASP.NET Core
signale que ses clés de protection des données ne sont pas conservées (`DataProtection`) : ces
clés ne servent qu'aux cookies et aux formulaires, que l'API n'utilise pas.

## Déploiement

Le sous-chart [`infra/helm/charts/catalog-service`](../../infra/helm/charts/catalog-service)
déploie le service : sondes `startup`, `liveness` (`/health/live`) et `readiness`
(`/health/ready`), ressources pour le HPA, conteneur durci, et un **Job de migration** lancé
avant chaque installation ou mise à jour (hook Helm). La chaîne de connexion vient d'un Secret
créé avec la base par [`infra/data`](../../infra/data/README.md#les-bases-postgresql), nommé dans
`database.existingSecret`.

## Commandes

Depuis ce dossier, avec le SDK .NET 10 :

```bash
dotnet restore
dotnet build -c Release
dotnet test -c Release                                  # tous les tests (Docker requis)
dotnet test -c Release --filter "Category!=Integration"  # sans Docker : tout sauf PostgreSQL

# Après un changement voulu de l'API : régénérer le contrat, puis relire son diff
UPDATE_OPENAPI_CONTRACT=1 dotnet test -c Release

# Base PostgreSQL : définir la chaîne de connexion (voir env.example), puis
dotnet run --project src/CatalogService -- migrate   # migrations + seed, puis arrêt (sans Keycloak)

# Après une modification du modèle : créer une migration
dotnet tool restore
dotnet ef migrations add <Nom> --project src/CatalogService --output-dir Data/Migrations
```

Le service n'applique **pas** les migrations à son démarrage : avec plusieurs pods (HPA),
chaque réplique le ferait. Le Job de migration du chart lance la commande `migrate` une seule fois.

Sur une base vierge, le premier `migrate` journalise un `fail:` d'EF Core sur
`SELECT … FROM "__EFMigrationsHistory"`, parce que la table n'existe pas encore. EF Core la crée
ensuite, puis applique les migrations et le seed ; le second lancement est propre (constaté le
18/12/2026, GF-40).

## Tests

| Groupe | Ce qu'il vérifie | Besoin |
|---|---|---|
| Unitaires | Règles des lignes de commande, seed, rôles Keycloak, configuration de l'authentification | — |
| API | Routes, rôles, jetons expirés, mal signés ou d'un autre émetteur, problem+json, santé, métriques, jeton absent des logs, cache en mémoire sans Redis | — |
| Contrat | Le document OpenAPI généré est identique à celui de `apis/openapi/` | — |
| Intégration (`Category=Integration`) | Migrations sur base vierge et relancées, contraintes PostgreSQL (prix, doublon, suppression), API sur la vraie base, service « non prêt » quand la base s'arrête, une lecture de la base partagée par deux copies grâce à Redis, carte servie en moins de 5 s quand Redis s'arrête | Docker (Testcontainers, `postgres:17-alpine`, `redis:8.12.2-alpine`) |

En CI, les runners Ubuntu de GitHub fournissent Docker : tous les groupes tournent.

## Suite

- À vérifier avec Keycloak (GF-30) et la gateway (GF-28) : un vrai jeton du realm `goodfood`
  donne bien ses rôles dans `realm_access.roles`, et React lit la carte via `/catalog/**`.
- Brancher les règles des lignes de commande à la Saga (GF-70, D-14).
