# delivery-service

Missions de livraison et suivi GPS (MongoDB). Stack : **Python 3.13, Django** (décisions D-01 et D-09 du
[livret Scrum](../../docs/livret-scrum.md)), responsable : Lukas.

> **État** : les missions, l'API du livreur et les messages de la Saga existent (GF-51), ainsi que le suivi GPS (GF-52),
> son flux temps réel (GF-53) et un trajet de démonstration (GF-54). L'image, les sondes, les métriques et le chart Helm
> (GF-55) aussi. Le service s'installe dans Minikube avec les autres ([`infra/minikube/`](../../infra/minikube/README.md)).

## Organisation

```text
delivery-service/
├── pyproject.toml, uv.lock     dépendances et réglages des outils ; versions figées
├── .python-version             version de Python, lue aussi par la CI
├── env.example                 modèle de configuration locale
├── src/config/                 configuration et routes Django
├── src/deliveries/views.py           routes du livreur et suivi du client
├── src/deliveries/access.py          jeton et rôle exigés avant chaque route
├── src/deliveries/tokens.py          vérification des JWT de Keycloak
├── src/deliveries/problems.py        réponses d'erreur
├── src/deliveries/delivery.py        mission, statuts et refus possibles
├── src/deliveries/delivery_store.py  missions dans MongoDB et changements de statut
├── src/deliveries/position.py        position GPS et ses contrôles
├── src/deliveries/position_store.py  historique des positions dans MongoDB
├── src/deliveries/tracking.py        qui peut envoyer une position, et quand
├── src/deliveries/tracking_stream.py flux temps réel du suivi (SSE)
├── src/deliveries/demo_route.py      trajet de démonstration, le même pour toutes les livraisons
├── src/deliveries/database.py        connexion à MongoDB
├── src/deliveries/messaging/         messages de la Saga : enveloppe, files, lecture, publication, boucle
└── tests/                      tests, sur de vrais MongoDB et RabbitMQ
```

## Règles

| Étape | Qui | Statut | Événement préparé |
|---|---|---|---|
| Demande de la Saga (`CreateDelivery`) | Saga | `AVAILABLE` | `DeliveryCreated` |
| Mission acceptée | Le premier livreur | `ACCEPTED` | |
| Commande récupérée au restaurant | Le même livreur | `PICKED_UP` | `DeliveryPickedUp` |
| En route, à la première position GPS reçue | Le même livreur | `IN_TRANSIT` | |
| Commande remise au client | Le même livreur | `DELIVERED` | `DeliveryCompleted` |

- **Un seul livreur par mission** : même si plusieurs acceptent en même temps, MongoDB n'en laisse passer qu'un.
- **Une seule mission par commande** : garanti par un index unique. Une nouvelle demande pour la même commande republie
  seulement la réponse.
- **Une action répétée ne change rien** : la même confirmation reçue deux fois ne prépare qu'un événement.
- **Le GPS n'est pas obligatoire** : on peut passer de `PICKED_UP` à `DELIVERED` sans `IN_TRANSIT`.
- **Une mission est un seul document**, avec ses événements à publier (`pendingEvents`) et les demandes déjà traitées
  (`handledRequestIds`). Le statut et son événement s'enregistrent donc ensemble, sans transaction : les transactions de
  MongoDB demanderaient un replica set.

## Messages de la Saga

Le contrat est dans [`apis/asyncapi/delivery-service.v1.yaml`](../../apis/asyncapi/delivery-service.v1.yaml). La commande
`run_service` lit les demandes et publie les événements, un message à la fois.

| Situation | Ce qui se passe |
|---|---|
| `CreateDelivery` | La mission est créée, puis `DeliveryCreated` est publié |
| Même message reçu deux fois (`eventId` déjà traité) | Ignoré |
| Nouvelle demande pour une commande qui a déjà sa mission | `DeliveryCreated` est republié |
| Base injoignable ou erreur imprévue | 3 nouveaux essais, à 5 s d'intervalle par défaut, puis `DeliveryFailed` |
| Message illisible ou contraire au contrat | File `.dlq` tout de suite, avec la raison dans l'en-tête `x-error` ; aucune réponse |
| RabbitMQ arrêté | Les événements restent dans la mission, publiés à son retour |

- **Doublons** : un événement peut partir deux fois avec le même `eventId`. Celui qui le reçoit doit ignorer le second.
- **Limite** : si la base se coupe juste après avoir enregistré la mission, et ne revient pas avant le dernier essai,
  `DeliveryFailed` part alors que la mission existe. `DeliveryCreated` suivra au retour de la base.

## API

Le contrat est dans [`apis/openapi/delivery-service.v1.json`](../../apis/openapi/delivery-service.v1.json).

| Route | Effet |
|---|---|
| `GET /deliveries/available` | Missions à prendre, les 50 plus anciennes |
| `GET /deliveries/mine` | Ses missions en cours |
| `POST /deliveries/{id}/accept` | Accepter la mission |
| `POST /deliveries/{id}/pickup` | Confirmer la récupération au restaurant |
| `POST /deliveries/{id}/complete` | Confirmer la remise au client |
| `POST /deliveries/{id}/positions` | Envoyer sa position |
| `GET /deliveries/{id}/route` | Pour le livreur et le client : départ, destination et trajet à afficher |
| `GET /deliveries/by-order/{orderId}` | Pour le client : statut et dernière position du livreur |
| `GET /deliveries/by-order/{orderId}/stream` | Le même suivi, en temps réel (SSE) |

- **Accès** : un JWT Keycloak avec le rôle `COURIER`. Le suivi d'une commande est réservé à son client et aux `ADMIN`. Une route qui ne déclare pas ses rôles ne répond à personne.
  Dans le cluster, le jeton porte l'adresse publique de Keycloak (`AUTH_ISSUER`), et les clés se lisent à son adresse
  interne (`AUTH_AUTHORITY`).
- **Refus** : `400` position invalide, `401` jeton invalide, `403` autre rôle, mission d'un autre livreur ou commande d'un autre client, `409` mission déjà prise ou étape sautée,
  `503` MongoDB ou Keycloak injoignable. Le champ `code` précise la cause.
- **Indications du client** (étage, digicode) : visibles seulement par le livreur qui a accepté la mission.

## Suivi GPS

- **Historique** : chaque position est un document GeoJSON de la collection `positions`, avec le livreur, l'heure du relevé
  et l'heure de réception.
- **Dernière position** : celle relevée le plus tard. Une position retardée par le réseau s'ajoute à l'historique, mais ne
  fait pas reculer le livreur sur la carte.
- **Coupure du réseau** : le téléphone peut renvoyer une position sans risque. Avec la même heure de relevé, elle n'est
  gardée qu'une fois.
- **Quand** : de l'acceptation à la remise au client. Ensuite, les positions sont refusées (`409`).
- **Horloge** : une position datée de plus d'une minute dans le futur est refusée ; elle resterait sinon « la dernière ».
- **Limite** : les positions sont gardées sans limite de durée ([stratégie de tests](../../docs/test-strategy.md)).

### Temps réel

Le flux SSE (décision D-04) envoie l'état actuel à la connexion, puis chaque changement, relu dans MongoDB toutes les 2 s.

- **Fin du flux** : commande livrée, jeton expiré ou base injoignable.
- **Coupure** : le client se reconnecte et reçoit d'abord l'état actuel, donc rien n'est perdu. Repli : relire
  `GET /deliveries/by-order/{orderId}` à intervalle régulier.
- **Navigateur** : lire le flux avec `fetch`, car le jeton passe par l'en-tête `Authorization`.
- **Gateway** (GF-32) : la route ne doit pas avoir de délai de réponse maximal.

### Trajet de démonstration

Le trajet est fixe, à Lille, sans appel à un fournisseur de cartes (décision D-05). Il ne dépend pas des adresses de la
commande. Afficher la mention `attribution` avec lui : ses points viennent d'OpenStreetMap
([recherche](../../docs/recherches/demo-route.md)).

Pour voir le livreur avancer sans téléphone, une fois le repas récupéré :

```bash
uv run python src/manage.py simulate_courier <orderId> --duration 120
```

Dans Minikube, avec les noms donnés dans [`infra/minikube`](../../infra/minikube/README.md) :

```bash
minikube kubectl -p <profil> -- --context <profil> -n <namespace> exec deployment/<release>-delivery-service -- \
  python src/manage.py simulate_courier <orderId> --duration 120
```

## Exploitation

- **Un seul processus** : `run_service` lance l'API, les flux de suivi, les messages de la Saga et les métriques.
- **Sondes**, sans jeton : `/health/live` (le processus répond) et `/health/ready` (MongoDB répond aussi).
- **Métriques** : `/metrics`, sur le port de gestion (8081), que la gateway ne publie pas. Missions par statut, positions
  reçues, flux ouverts, messages reçus et publiés.
- **Arrêt** : le message en cours est terminé, puis les flux encore ouverts sont coupés au bout de 5 s. Le client se
  reconnecte à un autre pod.
- **Helm** : chart [`delivery-service`](../../infra/helm/charts/delivery-service/values.yaml). Il lit deux Secrets,
  l'adresse de RabbitMQ et celle de MongoDB, créés par [`infra/data`](../../infra/data/README.md).

## Commandes

Depuis ce dossier, avec [uv](https://docs.astral.sh/uv/) :

```bash
uv sync
uv run ruff check .
uv run pytest          # Docker requis : MongoDB et RabbitMQ jetables

# Lancer le service : définir les variables d'env.example, puis
uv run python src/manage.py run_service      # Ctrl+C pour arrêter
```

Sans Docker, définir `MONGODB_URL` : les tests utilisent alors ce serveur. Ils y créent puis suppriment des bases
`test_deliveries_*`. De même, `RABBITMQ_URL` leur donne un broker. **Ils y suppriment les files `delivery-service.*`** : ne
pas donner un broker partagé.
