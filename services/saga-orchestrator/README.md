# saga-orchestrator

Pilote chaque commande de bout en bout : paiement, livraison, clôture, et compensations en cas
d'échec. ASP.NET Core (.NET 10), comme Order (décision D-01) ; état dans sa propre base
PostgreSQL. La Saga ne lit aucune base d'un autre service.

> **Statut : GF-43.** La machine d'état, sa persistance et sa messagerie sont faites et testées :
> la Saga écoute RabbitMQ, envoie ses commandes par une outbox, relève les délais dépassés,
> reconnaît un message déjà traité (inbox), et tient le redémarrage d'un pod et deux pods en même
> temps. L'image et le chart Helm arrivent avec GF-44.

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
│   ├── Messaging/         RabbitMQ : écoute, outbox, relevé des délais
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

## Messagerie

Noms des files et routing keys : [`apis/asyncapi/saga-orchestrator.v1.yaml`](../../apis/asyncapi/saga-orchestrator.v1.yaml).

- **Écoute** : la file `saga-orchestrator.events` reçoit `order.placed`, `payment.authorized`,
  `payment.failed`, `delivery.created`, `delivery.failed` et `delivery.completed`.
  `SagaEventHandler` verrouille la ligne de la Saga (`SELECT … FOR UPDATE`), applique l'événement
  à `OrderSaga`, écrit les commandes à envoyer dans l'outbox et valide le tout dans une seule
  transaction.
- **Message refusé** (illisible, version inconnue, champ obligatoire absent, Saga inconnue) : il
  part tout de suite dans `saga-orchestrator.events.dlq`. Une erreur passagère (base
  indisponible) repasse par `saga-orchestrator.events.retry`, au plus `RabbitMq__MaxRetries` fois,
  puis va dans la DLQ.
- **Envoi** : `OutboxPublisher` publie les lignes de `outbox_messages` avec confirmation du broker
  et l'option `mandatory`. Une commande qu'aucune file n'écoute (Payment ou Delivery pas encore
  déployés) n'est pas perdue : le broker la renvoie, elle reste dans l'outbox et repart au tour
  suivant.
- **Délais** : `DeadlineWatcher` relit toutes les `Saga__DeadlineCheckInterval` les sagas dont
  l'échéance est passée (`FOR UPDATE SKIP LOCKED`, par lots de 20), et renvoie la commande ou
  conclut (`OnDeadline`).
- **Idempotence** : chaque événement traité est enregistré dans `processed_messages` (clé :
  `eventId`), dans la même transaction que l'état de la Saga. Un message revu avec le même
  `eventId` (redelivery de RabbitMQ après l'arrêt d'un pod, nouvel essai après un échec passager)
  est ignoré. Un événement de même sens sous un autre `eventId` (Payment qui republie le même
  paiement) est ignoré par les règles de `OrderSaga`, car l'état a déjà avancé.
- **Plusieurs pods** : le verrou de la ligne fait passer l'un après l'autre deux événements, ou un
  événement et un délai, d'une même Saga ; `SKIP LOCKED` partage les délais et l'outbox entre les
  pods. Un doublon d'envoi reste possible si un pod tombe entre la confirmation du broker et le
  marquage de la ligne : Payment et Delivery reconnaissent le même `eventId`.
- **Redémarrage** : rien n'est gardé en mémoire. Un pod relancé reprend les commandes restées dans
  l'outbox, les délais passés pendant l'arrêt, et les messages que RabbitMQ n'a pas vu acquitter.

Les transitions sont journalisées par `SagaStepLog` : `MANUAL_INTERVENTION` en erreur, une
annulation et un nouvel essai en avertissement.

## Base

Tables `order_sagas` (clé `order_id`), `outbox_messages` et `processed_messages` (clé `event_id`). La base refuse un état inconnu, un montant qui n'est pas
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
| `Saga__DeadlineCheckInterval` | Intervalle entre deux relevés des délais dépassés | `00:00:05` |
| `RabbitMq__Uri` | Adresse du broker, mot de passe compris (un Secret en Kubernetes) | — (obligatoire si `Enabled`) |
| `RabbitMq__Enabled` | `false` : ni écoute ni envoi ; les commandes attendent dans l'outbox | `true` |
| `RabbitMq__MaxRetries` | Nouveaux essais d'un message en échec passager, avant la DLQ | `3` |
| `RabbitMq__RetryDelayMilliseconds` | Délai avant un nouvel essai (TTL de la file `.retry`) | `5000` |
| `RabbitMq__OutboxPollMilliseconds` | Intervalle entre deux lectures de l'outbox | `1000` |

Une valeur hors bornes (par exemple `Saga__MaxAttempts=0`) empêche le service de démarrer.

## Commandes

Depuis ce dossier :

```bash
dotnet build
dotnet test                                      # Docker requis (PostgreSQL et RabbitMQ)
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
| Contrats (`MessageContractTests`) | Chaque commande envoyée respecte son schéma de `apis/events/` ; les exemples des schémas se lisent ; chaque routing key du code figure dans `saga-orchestrator.v1.yaml` | — |
| Messagerie (`SagaMessagingTests`, `Category=Integration`) | Flux nominal, une commande par étape ; paiement refusé ; paiement muet relancé avec le même `eventId` puis annulation ; livraison impossible ; `PaymentAuthorized` et `OrderPlaced` reçus deux fois ; commande sans file d'écoute gardée dans l'outbox ; DLQ pour un message illisible, sans Saga, en version 2 ou sans adresse de livraison | Docker (`postgres:17-alpine`, `rabbitmq:4-management-alpine`) |
| Inbox (`SagaInboxTests`, `Category=Integration`) | Même `eventId` traité deux fois, à la suite ou par deux consommateurs en même temps : une seule commande ; deux événements différents d'une même Saga en même temps : traités l'un après l'autre ; message refusé non gardé | Docker (`postgres:17-alpine`) |
| Pods (`SagaPodTests`, `Category=Integration`) | Message redonné par RabbitMQ après l'arrêt d'un pod avant l'acquittement : ignoré, un seul paiement ; pod relancé qui envoie l'outbox et continue ; délai passé pendant l'arrêt traité au redémarrage ; deux pods sur les mêmes sagas : chaque commande une fois par essai | Docker (`postgres:17-alpine`, `rabbitmq:4-management-alpine`) |
