# apis/asyncapi

Contrats des échanges RabbitMQ (AsyncAPI 3.0). Les schémas JSON des messages et leurs exemples
sont dans [`apis/events/`](../events).

> **Statut : décidé** (GF-70, 23/12/2026, décisions D-19 et D-22 à D-26 du
> [livret](../../docs/livret-scrum.md#5-décisions-déquipe)). Contrats : Alexis (D-06).

| Fichier | Contenu |
|---|---|
| [`saga-orchestrator.v1.yaml`](saga-orchestrator.v1.yaml) | Ce que la Saga écoute et envoie, avec le flux nominal et les échecs |
| [`order-service.v1.yaml`](order-service.v1.yaml) | Ce qu'Order Service publie et consomme |
| [`payment-service.v1.yaml`](payment-service.v1.yaml) | Ce que Payment Service publie et consomme (Lukas, arrive avec la PR #46) |
| [`delivery-service.v1.yaml`](delivery-service.v1.yaml) | Ce que Delivery Service publie et consomme |
| [`notification-service.v1.yaml`](notification-service.v1.yaml) | Ce que Notification Service consomme |

Chaque fichier décrit les files du service et les messages qu'il envoie ; la Saga y est le
seul service qui envoie des commandes. Le flux complet est dans la description de
`saga-orchestrator.v1.yaml`. Pour vérifier un fichier :
`npx -y @asyncapi/cli validate apis/asyncapi/<fichier>`.

## Conventions

**Exchanges** (durables) :

| Exchange | Type | Usage |
|---|---|---|
| `goodfood.events` | `topic` | Événements : un fait qui s'est produit, publié pour qui veut l'écouter (`OrderPlaced`, `PaymentAuthorized`…) |
| `goodfood.commands` | `direct` | Commandes : une demande adressée à un seul service (`CancelOrder`, `CompleteOrder`, `InitiatePayment`…) |
| `goodfood.dlx` | `direct` | Messages non traitables, vers la file `.dlq` du service qui les a refusés |

**Routing keys** : `<service>.<fait>` pour un événement (`order.placed`), `<service cible>.<action>`
pour une commande (`order.cancel`, `order.complete`).

**Files** : chaque service possède les siennes, nommées d'après lui : `<service>.commands` pour
les commandes qu'il reçoit, `<service>.events` pour les événements auxquels il s'abonne, plus
`<file>.retry` et `<file>.dlq`. Un service ne lit jamais la file d'un autre.

**Message** : corps JSON en UTF-8 avec l'enveloppe commune
([`envelope.v1.schema.json`](../events/envelope.v1.schema.json)) : `eventId`, `eventType`,
`eventVersion`, `correlationId`, `orderId`, `occurredAt`, et `payload`. Les propriétés AMQP
reprennent l'enveloppe : `message_id` = `eventId`, `type` = `eventType`, `correlation_id` =
`correlationId`, `content_type` = `application/json`, `delivery_mode` = 2 (persistant).

**Idempotence** : un consommateur garde les `eventId` déjà traités et ignore un message déjà vu.
Un producteur peut donc publier deux fois le même message, par exemple après une reprise.

**Retries et DLQ** :
- une erreur passagère (base injoignable…) renvoie le message dans `<file>.retry`, qui le rend à
  la file principale après un délai (TTL) ; l'en-tête `x-retry-count` compte les essais ;
- après 3 nouveaux essais, ou tout de suite pour un message non traitable (JSON illisible, type ou
  version inconnus, commande inconnue, transition impossible), le message part dans `<file>.dlq`
  par `goodfood.dlx`, où il reste pour analyse.

**Versions** : un changement cassant d'un message crée une nouvelle version (`eventVersion`, et un
nouveau fichier de schéma `…v2.schema.json`). Un consommateur refuse une version qu'il ne connaît
pas (DLQ).
