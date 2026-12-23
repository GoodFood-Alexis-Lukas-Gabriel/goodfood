# payment-service

Paiement des commandes : Stripe Sandbox et Mock local (PostgreSQL). Stack : **Python 3.13, Django 5.2 LTS**
(décisions D-01 et D-09 du [livret Scrum](../../docs/livret-scrum.md)), responsable : Lukas.

> **État** : l'interface des prestataires et le modèle de paiement (GF-45). Restent le Mock (GF-46), Stripe (GF-47),
> les messages de la Saga (GF-48), puis l'image, les sondes et les métriques (GF-49).

## Organisation

```text
payment-service/
├── pyproject.toml, uv.lock     dépendances et réglages des outils ; versions figées
├── .python-version             version de Python, lue aussi par la CI
├── env.example                 modèle de configuration locale
├── src/config/                 configuration Django
├── src/payments/providers.py   interface PaymentProvider, demande et réponse communes
├── src/payments/models.py      modèle Payment et ses règles
├── src/payments/migrations/    migrations PostgreSQL
└── tests/                      tests, sur une vraie base PostgreSQL
```

## Règles

- **Réponse du prestataire** : `AUTHORIZED`, `DECLINED` ou `ERROR`. Un timeout ou une panne est une `ERROR` : on ne sait
  pas si le paiement est passé, donc ce n'est ni un succès ni un refus.
- **Statut du paiement** : `PENDING`, puis `AUTHORIZED` ou `DECLINED`, qui ne changent plus. Une `ERROR` le laisse en
  `PENDING` ; un nouvel essai reprend la même clé d'idempotence (l'`id` du paiement).
- **Un seul paiement par commande** : garanti par une contrainte d'unicité en base, même si deux demandes arrivent
  en même temps.
- **Aucune donnée de carte** : ni dans la demande, ni en base. Seuls la référence du prestataire, le montant et le statut
  sont gardés.

`PaymentProvider` n'a qu'`authorize`. La capture et l'annulation dépendent d'un choix à confirmer en équipe
([stratégie de tests](../../docs/test-strategy.md), §10, APP-4) ; elles s'ajouteront à l'interface s'il est confirmé.

## Commandes

Depuis ce dossier, avec [uv](https://docs.astral.sh/uv/) :

```bash
uv sync
uv run ruff check .
uv run pytest                          # Docker requis : un PostgreSQL jetable est lancé

# Base locale : définir les variables d'env.example, puis
uv run python src/manage.py migrate

# Après un changement du modèle
uv run python src/manage.py makemigrations payments --name <nom>
```

Sans Docker, définir `DATABASE_HOST` et les autres variables d'`env.example` : les tests utilisent alors ce serveur
PostgreSQL. Ils y créent puis suppriment une base `test_payments` ; le compte doit avoir le droit d'en créer une.
