# delivery-service

Missions de livraison et suivi GPS (MongoDB). Stack : **Python 3.13, Django** (décisions D-01 et D-09 du
[livret Scrum](../../docs/livret-scrum.md)), responsable : Lukas.

> **État** : les missions et l'API du livreur existent (GF-51, en cours). Il manque les messages RabbitMQ : sans eux, aucune
> mission n'est créée et aucun événement n'est publié. Le suivi GPS (GF-52, GF-53) et l'image (GF-55) viendront ensuite.

## Organisation

```text
delivery-service/
├── pyproject.toml, uv.lock     dépendances et réglages des outils ; versions figées
├── .python-version             version de Python, lue aussi par la CI
├── env.example                 modèle de configuration locale
├── src/config/                 configuration et routes Django
├── src/deliveries/views.py           routes du livreur
├── src/deliveries/access.py          jeton et rôle exigés avant chaque route
├── src/deliveries/tokens.py          vérification des JWT de Keycloak
├── src/deliveries/problems.py        réponses d'erreur
├── src/deliveries/delivery.py        mission, statuts et refus possibles
├── src/deliveries/delivery_store.py  missions dans MongoDB et changements de statut
├── src/deliveries/database.py        connexion à MongoDB
└── tests/                      tests, sur un vrai MongoDB
```

## Règles

| Étape | Qui | Statut | Événement préparé |
|---|---|---|---|
| Demande de la Saga (`CreateDelivery`) | Saga | `AVAILABLE` | `DeliveryCreated` |
| Mission acceptée | Le premier livreur | `ACCEPTED` | |
| Commande récupérée au restaurant | Le même livreur | `PICKED_UP` | `DeliveryPickedUp` |
| En route, à la première position GPS reçue (GF-52) | Le même livreur | `IN_TRANSIT` | |
| Commande remise au client | Le même livreur | `DELIVERED` | `DeliveryCompleted` |

- **Un seul livreur par mission** : même si plusieurs acceptent en même temps, MongoDB n'en laisse passer qu'un.
- **Une seule mission par commande** : garanti par un index unique. Une nouvelle demande pour la même commande republie
  seulement la réponse.
- **Une action répétée ne change rien** : la même confirmation reçue deux fois ne prépare qu'un événement.
- **Le GPS n'est pas obligatoire** : on peut passer de `PICKED_UP` à `DELIVERED` sans `IN_TRANSIT`.
- **Une mission est un seul document**, avec ses événements à publier (`pendingEvents`) et les demandes déjà traitées
  (`handledRequestIds`). Le statut et son événement s'enregistrent donc ensemble, sans transaction : les transactions de
  MongoDB demanderaient un replica set.

## API du livreur

Le contrat est dans [`apis/openapi/delivery-service.v1.json`](../../apis/openapi/delivery-service.v1.json).

| Route | Effet |
|---|---|
| `GET /deliveries/available` | Missions à prendre, les 50 plus anciennes |
| `GET /deliveries/mine` | Ses missions en cours |
| `POST /deliveries/{id}/accept` | Accepter la mission |
| `POST /deliveries/{id}/pickup` | Confirmer la récupération au restaurant |
| `POST /deliveries/{id}/complete` | Confirmer la remise au client |

- **Accès** : un JWT Keycloak avec le rôle `COURIER`. Une route qui ne déclare pas ses rôles ne répond à personne.
- **Refus** : `401` jeton invalide, `403` autre rôle ou mission d'un autre livreur, `409` mission déjà prise ou étape sautée,
  `503` MongoDB ou Keycloak injoignable. Le champ `code` précise la cause.
- **Indications du client** (étage, digicode) : visibles seulement par le livreur qui a accepté la mission.

## Commandes

Depuis ce dossier, avec [uv](https://docs.astral.sh/uv/) :

```bash
uv sync
uv run ruff check .
uv run pytest          # Docker requis : MongoDB jetable

# Lancer l'API : définir les variables d'env.example, puis
uv run python src/manage.py runserver --noreload
```

Sans Docker, définir `MONGODB_URL` : les tests utilisent alors ce serveur. Ils y créent puis suppriment des bases
`test_deliveries_*`.
