# apis/events

Schémas JSON des messages RabbitMQ (JSON Schema 2020-12) et exemples de messages. Les
conventions (exchanges, routing keys, retries, DLQ) et qui envoie quoi à qui sont dans
[`apis/asyncapi/`](../asyncapi).

> **Statut : décidé** (GF-70, décisions D-19 et D-22 à D-26 du [livret](../../docs/livret-scrum.md#5-décisions-déquipe)).

| Schéma | Message | Producteur → consommateurs | Exemple |
|---|---|---|---|
| [`envelope.v1.schema.json`](envelope.v1.schema.json) | Enveloppe commune | Tous | — |
| [`address.v1.schema.json`](address.v1.schema.json) | Adresse postale (pas un message) | Reprise par `OrderPlaced` et `CreateDelivery` | — |
| [`order-placed.v1.schema.json`](order-placed.v1.schema.json) | `OrderPlaced` | Order → Saga, Notification | [exemple](examples/order-placed.v1.json) |
| [`order-cancelled.v1.schema.json`](order-cancelled.v1.schema.json) | `OrderCancelled` | Order → Notification (GF-100) | [exemple](examples/order-cancelled.v1.json) |
| [`cancel-order.v1.schema.json`](cancel-order.v1.schema.json) | `CancelOrder` | Saga → Order | [exemple](examples/cancel-order.v1.json) |
| [`complete-order.v1.schema.json`](complete-order.v1.schema.json) | `CompleteOrder` | Saga → Order | [exemple](examples/complete-order.v1.json) |
| [`initiate-payment.v1.schema.json`](initiate-payment.v1.schema.json) | `InitiatePayment` | Saga → Payment | [exemple](examples/initiate-payment.v1.json) |
| [`payment-authorized.v1.schema.json`](payment-authorized.v1.schema.json) | `PaymentAuthorized` | Payment → Saga, Order | [exemple](examples/payment-authorized.v1.json) |
| [`payment-failed.v1.schema.json`](payment-failed.v1.schema.json) | `PaymentFailed` | Payment → Saga | [exemple](examples/payment-failed.v1.json) |
| [`create-delivery.v1.schema.json`](create-delivery.v1.schema.json) | `CreateDelivery` | Saga → Delivery | [exemple](examples/create-delivery.v1.json) |
| [`delivery-created.v1.schema.json`](delivery-created.v1.schema.json) | `DeliveryCreated` | Delivery → Saga, Order | [exemple](examples/delivery-created.v1.json) |
| [`delivery-failed.v1.schema.json`](delivery-failed.v1.schema.json) | `DeliveryFailed` | Delivery → Saga | [exemple](examples/delivery-failed.v1.json) |
| [`delivery-picked-up.v1.schema.json`](delivery-picked-up.v1.schema.json) | `DeliveryPickedUp` | Delivery → Order | [exemple](examples/delivery-picked-up.v1.json) |
| [`delivery-completed.v1.schema.json`](delivery-completed.v1.schema.json) | `DeliveryCompleted` | Delivery → Saga, Notification | [exemple](examples/delivery-completed.v1.json) |

Chaque schéma de message reprend l'enveloppe et décrit son `payload`.

**Identifiants** : le `$id` d'un schéma est une URL, `https://goodfood.example/events/<fichier>`,
et un schéma en cite un autre par son nom de fichier (`"$ref": "envelope.v1.schema.json"`). Le
validateur résout ce nom par rapport au `$id`, donc vers le fichier voisin : il suffit de charger
les fichiers de ce dossier, sans réseau. Le domaine `goodfood.example` est réservé aux exemples
(RFC 2606) : l'URL n'est jamais téléchargée. Une forme `urn:` n'était pas résolue par la CLI
AsyncAPI.

**Vérifications** : les tests d'Order Service (`EventContractTests`) valident chaque exemple de
ce dossier avec le schéma de même nom, et les messages qu'Order produit ; ceux de Payment font de
même pour les siens. Un schéma de message ajouté sans exemple fait échouer les tests d'Order.

Montants en euros, en nombre JSON à deux décimales ; dates en UTC, ISO 8601. Un champ facultatif
sans valeur est absent, jamais `null`.
