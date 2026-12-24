# saga-orchestrator

Pilote chaque commande de bout en bout : paiement, livraison, clôture, et compensations en cas
d'échec. ASP.NET Core (.NET 10), comme Order (décision D-01) ; état dans sa propre base
PostgreSQL. La Saga ne lit aucune base d'un autre service.

> **Statut : GF-41.** La machine d'état et sa persistance sont faites et testées. L'écoute de
> RabbitMQ, l'envoi des commandes et le relevé des délais arrivent avec GF-42 ; l'idempotence à
> la réception et la reprise, avec GF-43 ; l'image et le chart Helm, avec GF-44.

## Organisation

```text
saga-orchestrator/
├── SagaOrchestrator.slnx
├── global.json            version du SDK .NET, lue par la CI
├── dotnet-tools.json      dotnet-ef, à la même version qu'EF Core
├── env.example            variables à définir en local
├── src/SagaOrchestrator/
│   ├── Domain/            machine d'état (OrderSaga), états, commandes, délais
│   ├── Data/              EF Core, PostgreSQL, migrations
│   └── Program.cs         sondes de santé et commande « migrate »
└── tests/SagaOrchestrator.Tests/
```

## Machine d'état

Diagramme, états, délais et règles : [docs/saga-state-machine.md](../../docs/saga-state-machine.md).

`OrderSaga` est une classe sans dépendance. Chaque méthode `On…` reçoit un fait
(`OnPaymentAuthorized`, `OnDeliveryCompleted`, `OnDeadline`…) et rend un `SagaStep` :
- `Outcome` : `Moved` (changement d'état), `Retried` (même commande renvoyée) ou `Ignored`
  (doublon, retard, désordre, délai pas encore passé) ;
- `From`, `To` et `Reason`, pour journaliser la transition ;
- `Commands` : les commandes à envoyer (`InitiatePayment`, `CreateDelivery`, `CancelOrder`,
  `CompleteOrder`). Le `CommandId` de chacune devient l'`eventId` du message ; un nouvel essai
  garde le même.

La Saga recopie le nom du restaurant et les deux adresses d'`OrderPlaced` dans `CreateDelivery`
sans les vérifier (D-22) : ils sont gardés dans une colonne `jsonb` (`delivery`).

## Base

Table `order_sagas`, clé `order_id`. La base refuse un état inconnu, un montant qui n'est pas
positif et un numéro d'essai négatif. L'état est écrit en clair (`PAYMENT_PENDING`…), et
`SagaStateCodes` est le seul endroit qui définit ces codes. L'index `ix_order_sagas_deadline` sert
à retrouver les sagas dont le délai est passé.

## Configuration

Voir [`env.example`](env.example) :

| Variable | Rôle | Défaut |
|---|---|---|
| `ConnectionStrings__Sagas` | Base PostgreSQL de la Saga | — (obligatoire) |
| `Saga__StepTimeout` | Attente d'une réponse de Payment ou de la création de la mission, par essai | `00:00:30` |
| `Saga__MaxAttempts` | Envois d'une même commande, le premier compris | `3` |
| `Saga__DeliveryTimeout` | Attente de la confirmation de la livraison | `02:00:00` |

Une valeur hors bornes (par exemple `Saga__MaxAttempts=0`) empêche le service de démarrer.

## Commandes

Depuis ce dossier :

```bash
dotnet build
dotnet test                                      # Docker requis pour les tests PostgreSQL
dotnet test --filter "Category!=Integration"     # sans Docker

# Base locale : définir les variables d'env.example, puis
dotnet run --project src/SagaOrchestrator -- migrate   # applique les migrations et s'arrête
dotnet run --project src/SagaOrchestrator              # sondes /health/live et /health/ready

# Après un changement du modèle
dotnet tool restore
dotnet ef migrations add <Nom> --project src/SagaOrchestrator --output-dir Data/Migrations
```

Les migrations ne se lancent pas au démarrage : avec plusieurs pods, chaque réplique le ferait.

## Tests

| Groupe | Ce qu'il vérifie | Besoin |
|---|---|---|
| Machine d'état (`OrderSagaTests`) | Flux nominal ; paiement refusé ; livraison impossible ; délais : nouvel essai avec le même `eventId`, puis annulation ou intervention manuelle ; paiement arrivé après l'annulation ; doublons, retards et désordre ignorés ; états finaux immobiles | — |
| Codes et délais (`SagaCodesTests`) | Codes des états, longueur des raisons d'échec, délais par défaut et bornes | — |
| PostgreSQL (`PostgresSagaTests`, `Category=Integration`) | Migrations sur base vierge ; état, échéance et adresses relus ; reprise après redémarrage depuis la base ; état stocké en clair ; état inconnu refusé ; recherche des délais dépassés | Docker (Testcontainers, `postgres:17-alpine`) |
