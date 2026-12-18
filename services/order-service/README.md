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
│   ├── Domain/                  Order, OrderItem, OrderStatus, règles d'une commande
│   └── Data/                    DbContext, migrations EF Core (Data/Migrations)
└── tests/OrderService.Tests/    tests xUnit (unitaires, intégration PostgreSQL)
```

## Modèle

| Élément | Contenu |
|---|---|
| `Order` | Client (claim `sub` de Keycloak), restaurant, statut, montant total TTC en euros, date de création (UTC), lignes |
| `OrderItem` | Article de la carte (`MenuItemId` de Catalog), **libellé et prix unitaire copiés au moment de la commande**, quantité |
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

## Commandes

Depuis ce dossier, avec le SDK .NET 10 :

```bash
dotnet restore
dotnet build -c Release
dotnet test -c Release                                  # tous les tests (Docker requis)
dotnet test -c Release --filter "Category!=Integration"  # sans Docker

# Base locale : définir ConnectionStrings__Orders (voir env.example), puis
dotnet run --project src/OrderService -- migrate         # applique les migrations et s'arrête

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
| Unitaires | Total, prix et libellé figés, commande vide, bornes, doublons, total vu par le client, codes des statuts | — |
| Intégration (`Category=Integration`) | Migration sur base vierge ; relecture d'une commande et de ses lignes ; contraintes de la base ; suppression en cascade | Docker (Testcontainers, `postgres:17-alpine`) |

## Suite

- GF-38 : `POST /orders`, `GET /orders/{id}`, client tiré du JWT, cloisonnement entre clients.
- GF-39 : `OrderPlaced`, `CancelOrder`, `CompleteOrder` et les changements de statut.
- GF-40 : Dockerfile, métriques, chart Helm.
