# apis/events

Schémas JSON des messages RabbitMQ (JSON Schema 2020-12) et exemples de messages. Les
conventions (exchanges, routing keys, retries, DLQ) sont dans [`apis/asyncapi/`](../asyncapi).

> **Statut : proposition** (GF-39), à valider par l'équipe dans le cadre de GF-70.

| Schéma | Message | Producteur → consommateur | Exemple |
|---|---|---|---|
| [`envelope.v1.schema.json`](envelope.v1.schema.json) | Enveloppe commune | Tous | — |
| [`order-placed.v1.schema.json`](order-placed.v1.schema.json) | `OrderPlaced` | Order → Saga | [exemple](examples/order-placed.v1.json) |
| [`cancel-order.v1.schema.json`](cancel-order.v1.schema.json) | `CancelOrder` | Saga → Order | [exemple](examples/cancel-order.v1.json) |
| [`complete-order.v1.schema.json`](complete-order.v1.schema.json) | `CompleteOrder` | Saga → Order | [exemple](examples/complete-order.v1.json) |

Chaque schéma de message reprend l'enveloppe par `$ref` (`urn:goodfood:events:envelope:v1`) et
décrit son `payload`. Les tests d'Order Service vérifient que les exemples respectent les
schémas, et que les messages qu'il produit aussi (`EventContractTests`).

Montants en euros, en nombre JSON à deux décimales ; dates en UTC, ISO 8601.
