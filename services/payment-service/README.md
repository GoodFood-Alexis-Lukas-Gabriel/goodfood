# payment-service

Paiement des commandes : Stripe Sandbox et Mock local (PostgreSQL). Stack : **Python 3.13, Django 5.2 LTS**
(décisions D-01 et D-09 du [livret Scrum](../../docs/livret-scrum.md)), responsable : Lukas.

> **État** : l'interface des prestataires et le modèle de paiement (GF-45), le Mock (GF-46), les messages de la Saga
> (GF-48). Restent Stripe (GF-47), puis l'image, les sondes et les métriques (GF-49).

## Organisation

```text
payment-service/
├── pyproject.toml, uv.lock     dépendances et réglages des outils ; versions figées
├── .python-version             version de Python, lue aussi par la CI
├── env.example                 modèle de configuration locale
├── src/config/                 configuration Django
├── src/payments/providers.py   interface PaymentProvider, demande et réponse communes
├── src/payments/mock_provider.py       faux prestataire, sans réseau
├── src/payments/provider_selection.py  choix du prestataire par la configuration
├── src/payments/models.py      modèle Payment et ses règles, messages traités, outbox
├── src/payments/messaging/     messages de la Saga : enveloppe, files, traitement, outbox, boucle
├── src/payments/migrations/    migrations PostgreSQL
└── tests/                      tests, sur de vrais PostgreSQL et RabbitMQ
```

## Règles

- **Réponse du prestataire** : `AUTHORIZED`, `DECLINED` ou `ERROR`. Un timeout ou une panne est une `ERROR` : on ne sait
  pas si le paiement est passé, donc ce n'est ni un succès ni un refus.
- **Statut du paiement** : `PENDING`, puis `AUTHORIZED`, `DECLINED` ou `UNAVAILABLE`, qui ne changent plus. Une `ERROR` le
  laisse en `PENDING` ; un nouvel essai reprend la même clé d'idempotence (l'`id` du paiement). Après le dernier essai sans
  réponse, il passe en `UNAVAILABLE`.
- **Un seul paiement par commande** : garanti par une contrainte d'unicité en base, même si deux demandes arrivent
  en même temps.
- **Aucune donnée de carte** : ni dans la demande, ni en base. Seuls la référence du prestataire, le montant et le statut
  sont gardés.

`PaymentProvider` n'a qu'`authorize`. La capture et l'annulation dépendent d'un choix à confirmer en équipe
([stratégie de tests](../../docs/test-strategy.md), §10, APP-4) ; elles s'ajouteront à l'interface s'il est confirmé.

## Messages de la Saga

Le contrat est dans [`apis/asyncapi/payment-service.v1.yaml`](../../apis/asyncapi/payment-service.v1.yaml). La commande
`run_messaging` lit les demandes et publie les réponses, dans un seul processus, un message à la fois. Pour traiter plus de
paiements, on lance plus de pods.

| Situation | Ce qui se passe |
|---|---|
| `InitiatePayment` | Le prestataire est appelé, puis `PaymentAuthorized` ou `PaymentFailed` est publié |
| Même message reçu deux fois (`eventId` déjà traité) | Ignoré |
| Nouvelle demande pour un paiement déjà clos | La réponse est republiée, le prestataire n'est pas rappelé |
| Prestataire sans réponse | 3 nouveaux essais, à 5 s d'intervalle par défaut, puis `PaymentFailed` (`UNAVAILABLE`) |
| Autre erreur passagère (base injoignable…) | Mêmes essais, puis file `.dlq`, avec la raison dans l'en-tête `x-error` |
| Message illisible, type ou version inconnus, autre montant | File `.dlq` tout de suite |
| RabbitMQ arrêté | Les réponses restent dans la table `outbox_messages`, publiées à son retour |

Le statut du paiement, le message traité et la réponse s'enregistrent dans la même transaction. Une réponse peut être
publiée deux fois, par exemple après une coupure : la Saga ignore un `eventId` déjà vu.

Une commande dont le message finit en `.dlq` ne reçoit aucune réponse : il faut corriger la cause, puis renvoyer le message.
C'est aussi le cas si la base est coupée plus longtemps que les essais.

## Choisir le prestataire

La variable `PAYMENT_PROVIDER` nomme le prestataire. Seul `mock` existe pour l'instant ; c'est la valeur par défaut. Un nom
inconnu est une erreur : le service ne se rabat jamais en silence sur un autre prestataire.

Le Mock répond d'après le montant de la commande. En démonstration, il suffit donc de changer le panier :

| Montant | Réponse du Mock |
|---|---|
| Jusqu'à 100 € | Autorisé |
| De 100,01 € à 200 € | Refusé (`CARD_LIMIT_EXCEEDED`) |
| Plus de 200 € | Erreur (`TIMEOUT`), rendue sans attendre |

La même demande reçoit toujours la même réponse : un nouvel essai après un `TIMEOUT` du Mock échoue donc aussi. Les seuils
sont dans `mock_provider.py`. Un test de charge doit rester sous 100 €.

## Commandes

Depuis ce dossier, avec [uv](https://docs.astral.sh/uv/) :

```bash
uv sync
uv run ruff check .
uv run pytest                          # Docker requis : PostgreSQL et RabbitMQ jetables

# Base locale : définir les variables d'env.example, puis
uv run python src/manage.py migrate
uv run python src/manage.py run_messaging    # Ctrl+C pour arrêter

# Après un changement du modèle
uv run python src/manage.py makemigrations payments --name <nom>
```

Sans Docker, définir `DATABASE_HOST` et les autres variables d'`env.example` : les tests utilisent alors ce serveur
PostgreSQL. Ils y créent puis suppriment une base `test_payments` ; le compte doit avoir le droit d'en créer une. De même,
`RABBITMQ_URL` leur donne un broker. **Ils y suppriment les files `payment-service.*`** : ne pas donner un broker partagé.
