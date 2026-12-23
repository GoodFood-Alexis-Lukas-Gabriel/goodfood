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
│   ├── Domain/                  Restaurant, Product, MenuItem
│   └── Data/                    DbContext, seed, migrations EF Core (Data/Migrations)
└── tests/CatalogService.Tests/  tests xUnit
```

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

## Commandes

Depuis ce dossier, avec le SDK .NET 10 :

```bash
dotnet restore
dotnet build -c Release
dotnet test -c Release

# Base PostgreSQL : définir la chaîne de connexion (voir env.example), puis
dotnet run --project src/CatalogService -- migrate   # migrations + seed, puis arrêt

# Après une modification du modèle : créer une migration
dotnet tool restore
dotnet ef migrations add <Nom> --project src/CatalogService --output-dir Data/Migrations
```

Le service n'applique **pas** les migrations à son démarrage : avec plusieurs pods (HPA),
chaque réplique le ferait. Le déploiement lancera la commande `migrate` une seule fois
(Job Kubernetes, à prévoir avec GF-36).

## Suite

- GF-35 : API `GET /restaurants`, `/restaurants/{id}`, `/restaurants/{id}/menu`, santé, JWT, OpenAPI.
- GF-36 : tests d'intégration PostgreSQL, Dockerfile, probes, métriques, Helm.
