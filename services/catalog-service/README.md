# catalog-service

Restaurants, produits, prix et disponibilités (PostgreSQL). Stack : **ASP.NET Core, .NET 10**.
Responsable : Alexis (décision D-12 du [livret Scrum](../../docs/livret-scrum.md)).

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
├── src/CatalogService/
│   ├── Api/                     routes, réponses, sécurité du document OpenAPI
│   ├── Auth/                    validation des JWT Keycloak, rôles
│   ├── Domain/                  Restaurant, Product, MenuItem
│   └── Data/                    DbContext, seed, migrations EF Core (Data/Migrations)
└── tests/CatalogService.Tests/  tests xUnit (unitaires, API, contrat)
```

Le contrat OpenAPI est hors du module, dans
[`apis/openapi/catalog-service.v1.json`](../../apis/openapi/catalog-service.v1.json).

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

## API

| Route | Accès | Réponse |
|---|---|---|
| `GET /restaurants` | JWT, rôle `CUSTOMER` ou `ADMIN` | Liste des restaurants |
| `GET /restaurants/{id}` | idem | Un restaurant, ou `404` |
| `GET /restaurants/{id}/menu` | idem | La carte : prix et disponibilité de chaque produit, ou `404` |
| `GET /health/live` | anonyme | `200` si le processus répond |
| `GET /health/ready` | anonyme | `200` si la base répond, sinon `503` |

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

## Commandes

Depuis ce dossier, avec le SDK .NET 10 :

```bash
dotnet restore
dotnet build -c Release
dotnet test -c Release

# Après un changement voulu de l'API : régénérer le contrat, puis relire son diff
UPDATE_OPENAPI_CONTRACT=1 dotnet test -c Release

# Base PostgreSQL : définir la chaîne de connexion (voir env.example), puis
dotnet run --project src/CatalogService -- migrate   # migrations + seed, puis arrêt (sans Keycloak)

# Après une modification du modèle : créer une migration
dotnet tool restore
dotnet ef migrations add <Nom> --project src/CatalogService --output-dir Data/Migrations
```

Le service n'applique **pas** les migrations à son démarrage : avec plusieurs pods (HPA),
chaque réplique le ferait. Le déploiement lancera la commande `migrate` une seule fois
(Job Kubernetes, à prévoir avec GF-36).

## Suite

- GF-36 : tests d'intégration sur un vrai PostgreSQL, Dockerfile (image runtime .NET 10.0.16 ou plus,
  voir CVE-2026-128145), probes branchées sur `/health/live` et `/health/ready`, métriques, Helm.
- À vérifier avec Keycloak (GF-30) et la gateway (GF-28) : un vrai jeton du realm `goodfood`
  donne bien ses rôles dans `realm_access.roles`, et React lit la carte via `/catalog/**`.
