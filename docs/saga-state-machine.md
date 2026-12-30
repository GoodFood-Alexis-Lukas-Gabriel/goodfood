# Machine d'état de la Saga

La Saga pilote une commande de bout en bout : paiement, livraison, puis clôture. Elle ne lit
aucune base d'un autre service : tout ce qu'elle sait vient des messages RabbitMQ
([contrat](../apis/asyncapi/saga-orchestrator.v1.yaml)). Ticket GF-41, code dans
[`services/saga-orchestrator/`](../services/saga-orchestrator/README.md)
(`Domain/OrderSaga.cs`).

Une Saga par commande. Son identifiant est l'`orderId`, qui est aussi la clé de corrélation de
tous les messages. Son état est gardé dans la base PostgreSQL de la Saga (table `order_sagas`) :
après un redémarrage, elle reprend là où elle en était.

## Diagramme

```mermaid
stateDiagram-v2
    direction LR
    [*] --> PAYMENT_PENDING : OrderPlaced / InitiatePayment
    PAYMENT_PENDING --> DELIVERY_PENDING : PaymentAuthorized / CreateDelivery
    PAYMENT_PENDING --> CANCELLED : PaymentFailed, ou 3 essais sans réponse / CancelOrder
    DELIVERY_PENDING --> IN_DELIVERY : DeliveryCreated
    DELIVERY_PENDING --> COMPLETED : DeliveryCompleted (avant DeliveryCreated) / CompleteOrder
    DELIVERY_PENDING --> MANUAL_INTERVENTION : DeliveryFailed, ou 3 essais sans réponse
    IN_DELIVERY --> COMPLETED : DeliveryCompleted / CompleteOrder
    IN_DELIVERY --> MANUAL_INTERVENTION : pas de confirmation en 2 h
    CANCELLED --> MANUAL_INTERVENTION : PaymentAuthorized (client débité)
    COMPLETED --> [*]
    CANCELLED --> [*]
    MANUAL_INTERVENTION --> [*]
```

Sur une flèche : le fait reçu, puis, après « / », la commande envoyée.

## États

| État | Ce que la Saga attend | Délai | Si le délai passe |
|---|---|---|---|
| `PAYMENT_PENDING` | `PaymentAuthorized` ou `PaymentFailed` | 30 s par essai, 3 essais | Nouvel essai d'`InitiatePayment`, avec le même `eventId` ; après le 3ᵉ : `CANCELLED` (`PAYMENT_TIMEOUT`) |
| `DELIVERY_PENDING` | `DeliveryCreated` ou `DeliveryFailed` | 30 s par essai, 3 essais | Nouvel essai de `CreateDelivery`, avec le même `eventId` ; après le 3ᵉ : `MANUAL_INTERVENTION` (`DELIVERY_TIMEOUT`) |
| `IN_DELIVERY` | `DeliveryCompleted` | 2 h | `MANUAL_INTERVENTION` (`DELIVERY_NOT_CONFIRMED`) |
| `COMPLETED` | Rien : fin | — | — |
| `CANCELLED` | Rien, sauf un paiement arrivé trop tard | — | — |
| `MANUAL_INTERVENTION` | Une personne : le client a payé sans être livré, ou la livraison n'est pas confirmée | — | — |

Les délais sont dans la configuration (`Saga__StepTimeout`, `Saga__MaxAttempts`,
`Saga__DeliveryTimeout`), avec ces valeurs par défaut (décision D-28 du
[livret](livret-scrum.md#5-décisions-déquipe)).

## Règles

- **Paiement en une fois** (D-23) : après `PaymentAuthorized`, le client est débité. Un échec
  ensuite ne s'annule pas tout seul : la Saga passe en `MANUAL_INTERVENTION`, et le
  remboursement se fait à la main.
- **Paiement arrivé après l'annulation** (D-27) : Payment n'a pas répondu à temps, la commande
  est annulée, puis `PaymentAuthorized` arrive. Le client est débité pour une commande annulée :
  la Saga passe en `MANUAL_INTERVENTION` (`PAID_AFTER_CANCELLATION`) au lieu d'ignorer le message.
- **Rien ne recule** (APP-15) : un événement qui ne correspond plus à l'état (doublon, retard,
  désordre) est ignoré, et la Saga le signale dans son résultat pour qu'il soit tracé.
  `PaymentAuthorized` reçu deux fois ne demande donc qu'une livraison.
- **Désordre de Delivery** : `DeliveryCompleted` reçu avant `DeliveryCreated` termine quand même
  la commande ; le `DeliveryCreated` arrivé ensuite est ignoré. Les deux ordres donnent le même
  état final.
- **Même `eventId` à chaque essai** : un nouvel essai renvoie la même commande, avec le même
  `eventId`. Payment et Delivery reconnaissent le doublon (idempotence) : un essai de trop ne
  crée ni un second paiement ni une seconde livraison.

## Où en est la Saga

- L'écoute de RabbitMQ, l'envoi par une outbox et le relevé des délais (GF-42), l'inbox, le
  redémarrage d'un pod et deux pods en même temps (GF-43) sont faits : voir la section
  « Messagerie » du [README de la Saga](../services/saga-orchestrator/README.md).
- L'image Docker, les métriques et le sous-chart Helm sont faits (GF-44). Elle s'installe dans
  Minikube avec les autres services ([`infra/minikube/`](../infra/minikube/README.md)).
- Reste Delivery : tant que ce service n'est pas installé, chaque commande payée finit en
  `MANUAL_INTERVENTION`, faute de réponse à `CreateDelivery`.
