# apis/asyncapi

Contrats des échanges RabbitMQ (AsyncAPI 3.0). Les schémas JSON des messages et leurs exemples
sont dans [`apis/events/`](../events).

> **Statut : proposition** (GF-39, 18/12/2026), à valider par l'équipe dans le cadre de GF-70.
> Seuls les messages d'Order Service sont décrits : `OrderPlaced`, `CancelOrder`, `CompleteOrder`.
> Les messages de la Saga, de Payment et de Delivery restent à ajouter, avec les mêmes conventions.

| Fichier | Contenu |
|---|---|
| [`order-service.v1.yaml`](order-service.v1.yaml) | Ce qu'Order Service publie et consomme |

## Conventions proposées

**Exchanges** (durables) :

| Exchange | Type | Usage |
|---|---|---|
| `goodfood.events` | `topic` | Événements : un fait qui s'est produit, publié pour qui veut l'écouter (`OrderPlaced`, `PaymentAuthorized`…) |
| `goodfood.commands` | `direct` | Commandes : une demande adressée à un seul service (`CancelOrder`, `CompleteOrder`, `InitiatePayment`…) |
| `goodfood.dlx` | `direct` | Messages non traitables, vers la file `.dlq` du service qui les a refusés |

**Routing keys** : `<service>.<fait>` pour un événement (`order.placed`), `<service cible>.<action>`
pour une commande (`order.cancel`, `order.complete`).

**Files** : chaque service possède les siennes, nommées d'après lui : `<service>.commands` (ou
`<service>.<événement>` pour un abonnement), plus `<file>.retry` et `<file>.dlq`. Un service ne lit
jamais la file d'un autre.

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
- après 3 essais, ou tout de suite pour un message non traitable (JSON illisible, type ou
  version inconnus, commande inconnue, transition impossible), le message part dans `<file>.dlq`
  par `goodfood.dlx`, où il reste pour analyse.

**Versions** : un changement cassant d'un message crée une nouvelle version (`eventVersion`, et un
nouveau fichier de schéma `…v2.schema.json`). Un consommateur refuse une version qu'il ne connaît
pas (DLQ).
