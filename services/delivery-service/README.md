# delivery-service

Missions de livraison et suivi GPS (MongoDB). Stack : **Python 3.13, Django** (décisions D-01 et D-09 du
[livret Scrum](../../docs/livret-scrum.md)), responsable : Lukas.

> **État** : seules les règles des missions et leur enregistrement dans MongoDB existent (GF-51, en cours). Le service ne se
> lance pas encore : il manque l'API du livreur, les messages RabbitMQ, le suivi GPS (GF-52, GF-53) et l'image (GF-55).
> Django arrivera avec l'API.

## Organisation

```text
delivery-service/
├── pyproject.toml, uv.lock     dépendances et réglages des outils ; versions figées
├── .python-version             version de Python, lue aussi par la CI
├── env.example                 modèle de configuration locale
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
| En route | Le même livreur | `IN_TRANSIT` | |
| Commande remise au client | Le même livreur | `DELIVERED` | `DeliveryCompleted` |

- **Un seul livreur par mission** : même si plusieurs acceptent en même temps, MongoDB n'en laisse passer qu'un.
- **Une seule mission par commande** : garanti par un index unique. Une nouvelle demande pour la même commande republie
  seulement la réponse.
- **Une action répétée ne change rien** : la même confirmation reçue deux fois ne prépare qu'un événement.
- **Le GPS n'est pas obligatoire** : on peut passer de `PICKED_UP` à `DELIVERED` sans `IN_TRANSIT`.
- **Une mission est un seul document**, avec ses événements à publier (`pendingEvents`) et les demandes déjà traitées
  (`handledRequestIds`). Le statut et son événement s'enregistrent donc ensemble, sans transaction : les transactions de
  MongoDB demanderaient un replica set.

## Commandes

Depuis ce dossier, avec [uv](https://docs.astral.sh/uv/) :

```bash
uv sync
uv run ruff check .
uv run pytest          # Docker requis : MongoDB jetable
```

Sans Docker, définir `MONGODB_URL` : les tests utilisent alors ce serveur. Ils y créent puis suppriment des bases
`test_deliveries_*`.
