# payment-service

Paiement des commandes : Stripe Sandbox et Mock local (PostgreSQL). Stack : **Python 3.13, Django 5.2 LTS**
(décisions D-01 et D-09 du [livret Scrum](../../docs/livret-scrum.md)), responsable : Lukas.

> **État** : l'interface des prestataires et le modèle de paiement (GF-45), le Mock (GF-46), les messages de la Saga
> (GF-48), Stripe et ses webhooks (GF-47). L'image, les sondes, les métriques et le chart Helm
> (GF-49) sont testés en CI. Payment s'installe dans Minikube avec les autres services
> ([`deploy-goodfood.sh`](../../infra/minikube/README.md#déployer)) : essayé dans la CD le 24/12/2026, avec le Mock.

## Organisation

```text
payment-service/
├── pyproject.toml, uv.lock     dépendances et réglages des outils ; versions figées
├── .python-version             version de Python, lue aussi par la CI
├── env.example                 modèle de configuration locale
├── src/config/                 configuration Django
├── src/payments/providers.py   interface PaymentProvider, demande et réponse communes
├── src/payments/mock_provider.py       faux prestataire, sans réseau
├── src/payments/stripe_provider.py     Stripe, en Sandbox/Test uniquement
├── src/payments/stripe_webhook.py      route HTTP des webhooks Stripe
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
  réponse, la demande est annulée chez le prestataire et il passe en `UNAVAILABLE`. Si le client a en fait déjà été débité, il
  passe en `AUTHORIZED`.
- **Un seul paiement par commande** : garanti par une contrainte d'unicité en base, même si deux demandes arrivent
  en même temps.
- **Aucune donnée de carte** : ni dans la demande, ni en base. Seuls la référence du prestataire, le montant et le statut
  sont gardés.

Le paiement se fait en une fois : `AUTHORIZED` veut dire accepté **et prélevé** (décision de GF-70). Il n'y a ni capture
séparée, ni remboursement automatique : si la livraison échoue ensuite, le remboursement se fait à la main.

## Messages de la Saga

Le contrat est dans [`apis/asyncapi/payment-service.v1.yaml`](../../apis/asyncapi/payment-service.v1.yaml). La commande
`run_service` lit les demandes et publie les réponses, dans un seul processus, un message à la fois. Pour traiter plus de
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

La variable `PAYMENT_PROVIDER` nomme le prestataire : `mock` (par défaut) ou `stripe`. Un nom
inconnu est une erreur : le service ne se rabat jamais en silence sur un autre prestataire.

Le Mock répond d'après le montant de la commande. En démonstration, il suffit donc de changer le panier :

| Montant | Réponse du Mock |
|---|---|
| Jusqu'à 100 € | Autorisé |
| De 100,01 € à 200 € | Refusé (`CARD_LIMIT_EXCEEDED`) |
| Plus de 200 € | Erreur (`TIMEOUT`), rendue sans attendre |

La même demande reçoit toujours la même réponse : un nouvel essai après un `TIMEOUT` du Mock échoue donc aussi. Les seuils
sont dans `mock_provider.py`. Un test de charge doit rester sous 100 €.

### Stripe

Il faut `PAYMENT_PROVIDER=stripe` et `STRIPE_API_KEY`, la clé secrète de test de son propre sandbox. Une clé réelle est
refusée au démarrage. La clé ne va ni dans Git, ni dans les logs ; en Kubernetes, elle vient d'un Secret
([Payer avec Stripe](../../infra/minikube/README.md#payer-avec-stripe)). Dans le terminal, la taper avec `read -rsp`,
comme dans cette section : un `export STRIPE_API_KEY=…` la laisserait dans l'historique. Le secret des webhooks s'y lit
avec `stripe listen --print-secret`.

- **Prélèvement immédiat** : Stripe prélève dès que la carte est acceptée. Un paiement prélevé ne s'annule plus.
- **Réponse perdue** : le statut est relu chez Stripe avant de conclure. S'il reste inconnu au dernier essai, le paiement
  est annulé, sauf s'il se révèle déjà prélevé : il est alors enregistré comme payé. Si l'annulation
  échoue aussi, un message d'erreur demande une vérification à la main.
- **Erreur 500 de Stripe** : à la confirmation, un nouvel essai repart de zéro. À la création du paiement, il échoue aussi,
  car Stripe rejoue la même réponse pour la même clé d'idempotence : la commande est refusée (`UNAVAILABLE`), sans débit.
- **Carte** : la demande de la Saga n'en transmet pas. Tous les paiements utilisent la carte de test
  `STRIPE_PAYMENT_METHOD` : `pm_card_visa` est acceptée, `pm_card_visa_chargeDeclined` est refusée. Le montant ne change pas
  la réponse, contrairement au Mock. Une carte qui exige 3-D Secure est refusée.
- **Repli vers le Mock** : remettre `PAYMENT_PROVIDER=mock` et relancer le service. Les nouvelles commandes passent par le
  Mock ; un paiement déjà commencé chez Stripe est abandonné, pas repayé.
- **Message relancé depuis la `.dlq`** : le faire dans les 24 heures. Ensuite, Stripe peut oublier la clé d'idempotence et
  créer un second paiement.

### Webhooks Stripe

`POST /webhooks/stripe` reçoit les événements de Stripe. Elle débloque un paiement resté en `PENDING` parce que la réponse
de Stripe s'est perdue. C'est la seule route sans JWT, car Stripe n'en envoie pas : la signature est sa seule protection
([stratégie de tests](../../docs/test-strategy.md), APP-17).

| Webhook | Réponse | Effet |
|---|---|---|
| Signature fausse, absente ou de plus de 5 minutes | `400` | Aucun |
| Montant prélevé ou carte refusée, paiement en attente | `204` | Le statut est relu chez Stripe, puis enregistré |
| Reçu deux fois ou en retard, paiement déjà clos ou inconnu, autre événement | `204` | Aucun |
| Corps d'un million d'octets ou plus | `413` | Aucun ; refusé avant d'être lu |
| Statut impossible à relire : Stripe injoignable, en erreur, ou clé refusée | `503` | Aucun ; Stripe renverra le webhook |

La route ne publie rien. La Saga reçoit la réponse quand `InitiatePayment` est traité ou réessayé : si ce message est déjà
en `.dlq`, il faut le renvoyer.

Le contrat de cette route est dans
[`apis/openapi/payment-service.v1.json`](../../apis/openapi/payment-service.v1.json), écrit à la main. La CI échoue
s'il ne cite pas les mêmes routes et méthodes que le code, s'il lui manque une réponse vue par un test, ou si son exemple
ne débloque pas un paiement. Changer le contrat et le code dans la même PR.

En local, avec la [Stripe CLI](https://docs.stripe.com/stripe-cli), dans deux terminaux :

```bash
stripe listen --events payment_intent.succeeded,payment_intent.payment_failed \
  --forward-to localhost:8000/webhooks/stripe        # clé et STRIPE_WEBHOOK_SECRET : voir Stripe, plus haut
uv run python src/manage.py runserver --noreload
```

## Commandes

Depuis ce dossier, avec [uv](https://docs.astral.sh/uv/) :

```bash
uv sync
uv run ruff check .
uv run pytest                          # Docker requis : PostgreSQL et RabbitMQ jetables

# Base locale : définir les variables d'env.example (celles de Stripe : voir Stripe, plus haut), puis
uv run python src/manage.py migrate
uv run python src/manage.py run_service      # Ctrl+C pour arrêter

# Après un changement du modèle
uv run python src/manage.py makemigrations payments --name <nom>
```

Sans Docker, définir `DATABASE_HOST` et les autres variables d'`env.example` : les tests utilisent alors ce serveur
PostgreSQL. Ils y créent puis suppriment une base `test_payments` ; le compte doit avoir le droit d'en créer une. De même,
`RABBITMQ_URL` leur donne un broker. **Ils y suppriment les files `payment-service.*`** : ne pas donner un broker partagé.

Stripe est testé face à un faux serveur local, sans Internet. Pour vérifier les mêmes cas face au vrai Stripe, avec sa
propre clé de test dans `STRIPE_API_KEY` (voir [Stripe](#stripe), plus haut) :
`uv run pytest tests/test_stripe_sandbox.py`. Sans clé, ces tests sont ignorés.
