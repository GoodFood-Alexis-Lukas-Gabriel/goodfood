# Le parcours d'une commande : le test de parcours complet

Chaque service peut passer ses propres tests alors que plus aucune commande n'aboutit : il suffit qu'Order écrive `orderId`
quand la Saga attend `order_id`. Ce test le voit. Il se connecte comme un client et comme un livreur, puis passe deux vraies
commandes dans le GoodFood installé, par la gateway, comme le font le site et l'appli du livreur (risque APP-7 de la
[stratégie de tests](../../docs/test-strategy.md)). L'une va jusqu'à la remise du repas, l'autre a son paiement refusé.

Une commande passe par la gateway, la porte d'entrée, puis par Order, qui l'enregistre. La
[Saga](../../docs/saga-state-machine.md) demande ensuite le paiement à Payment, puis la livraison à Delivery. À partir d'Order,
ces services se parlent par messages, dans RabbitMQ.

C'est un script Bash, comme ceux d'`infra/`, avec les mêmes outils : rien de plus à installer. Pas de k6 ici : c'est un outil
de charge, que nous lançons sous Linux seulement (décision D-52). Un second test, [`run-site.sh`](#le-parcours-par-les-écrans),
commande par les écrans du site, dans un vrai navigateur, et un troisième,
[`run-courier-app.sh`](#le-parcours-dans-lappli-du-livreur), livre avec l'appli du livreur, sur un téléphone simulé. Ils s'ajoutent
à celui-ci, ils ne le remplacent pas.

## Lancer

### Sur son poste

1. [Démarrer le cluster](../../infra/minikube/README.md#démarrer), [déployer GoodFood](../../infra/minikube/README.md#déployer),
   puis [l'ouvrir](../../infra/minikube/README.md#ouvrir-goodfood). Garder ce terminal ouvert.
2. Dans un autre terminal, à la racine du dépôt (Git Bash sous Windows) :

   ```bash
   bash tests/end-to-end/run.sh
   ```

Quand tout va bien, il affiche ceci. Les identifiants et les durées changent à chaque essai :

```text
ok     connexion de demo-client et de demo-livreur
ok     carte de GoodFood Bruxelles Louise : Burger classique à 12.90 €
ok     commande de 12.90 € créée : 01a2…
ok     commande payée : PAID en 2 s
ok     mission de livraison créée en 1 s : 8da8…
ok     mission acceptée par demo-livreur : ACCEPTED
ok     repas récupéré au restaurant : PICKED_UP
ok     commande en livraison : IN_DELIVERY en 1 s
ok     livreur suivi en direct par demo-client, du restaurant à l'adresse de livraison
ok     repas remis au client : DELIVERED
ok     commande livrée, Saga close : DELIVERED en 1 s
ok     commande de 103.20 € créée : 01a2…
ok     commande annulée : CANCELLED en 3 s
ok     paiement refusé par le simulateur, pas en panne : DECLINED
ok     e-mail simulé « Votre commande GoodFood est reçue »
ok     e-mail simulé « Votre commande GoodFood est livrée »
ok     même identifiant de suivi dans les journaux : spring-cloud-gateway order-service saga-orchestrator payment-service delivery-service notification-service

Essai au vert.
```

### Dans la CD

`cd.yml` joue ce test après chaque déploiement, juste après la [petite charge](../performance/README.md). Pour le lancer à la
main, sans cluster sur son poste :

```bash
gh workflow run cd.yml --ref <branche>
```

Cette seule commande part de zéro : un Minikube neuf, l'installation de GoodFood, la petite charge, puis ce test. Le résultat
est dans l'étape « End-to-end test ».

## Ce qui est testé

| Étape | Ce qu'elle prouve |
|---|---|
| Connexion de `demo-client`, puis de `demo-livreur` | L'installation a créé les comptes, et la page de connexion marche par la gateway |
| Lecture d'une carte | Le catalogue est chargé, et le jeton est accepté |
| Une commande d'un seul plat, qui doit être payée | Order, la Saga et Payment se comprennent |
| Une mission de livraison, que le client trouve par sa commande | La Saga et Delivery se comprennent |
| Le livreur accepte la mission, puis récupère le repas : la commande doit passer à `IN_DELIVERY` | Order suit la livraison |
| Le client ouvre le flux de suivi, le livreur envoie une nouvelle position : le client doit la recevoir sans rien redemander | Le suivi en direct traverse la gateway |
| Le livreur remet le repas : la commande doit passer à `DELIVERED` | La Saga est close : Order ne prend ce statut que sur son ordre |
| Le même plat, en assez grand nombre pour que le paiement soit refusé : la commande doit passer à `CANCELLED` | Un paiement refusé annule la commande |
| `DECLINED` dans le journal de Payment, pour cette commande | Le simulateur l'a vraiment refusée. Un prestataire en panne annule aussi la commande : le statut seul ne dit pas lequel des deux |
| Les e-mails « commande reçue » et « commande livrée », écrits par le simulateur de Notification | Notification reçoit les messages d'Order et de Delivery |
| Le même identifiant de suivi (`correlationId`), dans les journaux de la gateway, d'Order, de la Saga, de Payment, de Delivery et de Notification | Une commande se suit d'un service à l'autre (risque OBS-3) |

- **Le simulateur de paiement, le Mock, répond d'après le montant** : il accepte une petite commande, en refuse une plus chère,
  et fait comme s'il ne répondait pas au-delà ([ses seuils](../../services/payment-service/README.md#choisir-le-prestataire)).
  Le test choisit donc la quantité d'après le prix du plat.
- **Chaque étape a 60 secondes** pour arriver au bon statut. C'est moins que les 90 secondes après lesquelles la Saga
  abandonne une étape (décision D-28 du [livret](../../docs/livret-scrum.md)). Pour la commande payée, `DELIVERY_PENDING` est
  accepté aussi : la mission se crée tout de suite après le paiement.
- **Les deux positions sont le départ et l'arrivée du trajet de démonstration**, demandé à Delivery (décision D-05).
- **Notification est un bonus.** Éteinte, elle ne met pas l'essai au rouge : il affiche « Notification n'est pas installée :
  e-mails pas testés. »

## Ce qui n'est pas testé

- **Les écrans** : ceux du site ont [leur propre test](#le-parcours-par-les-écrans), ceux du livreur
  [le leur](#le-parcours-dans-lappli-du-livreur).
- **Deux livreurs qui acceptent la même mission, une position en retard, un livreur qui agit sur la mission d'un autre** : ce
  sont les tests de [Delivery](../../services/delivery-service/README.md) qui les contrôlent.
- **« Payée une seule fois »** : c'est le [test de charge](../performance/README.md) qui le contrôle, en envoyant deux fois
  chacune de ses commandes. Ici, seul `run-site.sh` double-clique, et il ne compte que les commandes envoyées.
- **L'e-mail « commande annulée »** : Order n'annonce pas encore les annulations (décision D-26 du livret).
- **L'identifiant de suivi chez Catalog** : Order le lui donne, mais Catalog ne l'écrit pas encore dans son journal.
- **Stripe et Mailjet** : l'essai refuse de partir si l'un des deux est branché.

## Le parcours par les écrans

`run.sh` appelle l'API : une page cassée, un bouton qui n'envoie rien ou un site que la gateway ne sert plus le laissent au
vert. `run-site.sh` ouvre le site dans un vrai navigateur et commande comme une cliente. Le livreur, lui, passe par l'API : son
appli a [son propre essai](#le-parcours-dans-lappli-du-livreur).

```bash
cd apps/customer-web && npm ci && npx playwright install chromium && cd ../..   # une seule fois
bash tests/end-to-end/run-site.sh --project=chrome
```

**Prérequis** : ceux de `run.sh`, GoodFood ouvert, et Node.js dans la version de
[`.nvmrc`](../../apps/customer-web/.nvmrc).

Sans `--project=chrome`, `run-site.sh` joue aussi le parcours sur le moteur de Safari, à installer avec
`npx playwright install webkit`. La CD joue les deux, après les pannes provoquées.

| Parcours | Ce qu'il prouve | Moteurs |
|---|---|---|
| Se connecter, choisir un plat, **double-cliquer** sur « Commander », suivre la commande et le livreur sur la carte jusqu'à « Livrée », la retrouver dans « Mes commandes » | Le site, la gateway, Keycloak et les services marchent ensemble. Le double clic n'envoie qu'une commande. La position du livreur arrive par le flux de Delivery, sans relecture | Chrome, Safari |
| Recharger une page, puis se reconnecter d'un clic | La gateway ouvre une page du site par son adresse, et la connexion ramène au même endroit | Chrome |
| Commander assez cher pour que le paiement soit refusé | La page dit « Votre commande a été annulée » | Chrome |

Sur chaque page du site traversée (pas celle de Keycloak) : aucune faute d'accessibilité trouvée par axe, contraste compris.
À la fin de chaque parcours : aucune erreur ni avertissement dans le navigateur, et aucun appel hors de l'adresse de GoodFood.

Il ne voit pas le badge « Hors direct » : il faudrait attendre 30 secondes sans position. Les tests du site le couvrent.

- **Le code** est dans [`apps/customer-web/tests/`](../../apps/customer-web/tests), à côté du site qu'il vérifie.
- **Un échec** affiche l'étape ratée et laisse une capture d'écran dans `apps/customer-web/test-results/journey/`. La CD joint
  ces captures au run, rien d'autre : les autres fichiers de Playwright peuvent contenir un jeton, et la CD est publique.
- **Ce qu'il laisse** : deux commandes livrées et une annulée dans la liste de `demo-client` (une seule livrée avec
  `--project=chrome`), et autant de missions livrées au nom de `demo-livreur`, avec une position chacune.
- **Changer un texte du site** qu'il cherche (« Se connecter », « Bon appétit ! »…) le met au rouge : corriger les deux ensemble.

## Le parcours dans l'appli du livreur

`npm test` joue le livreur avec un faux GoodFood et un faux téléphone : il reste au vert quand une nouvelle version de Capacitor
casse le retour de connexion ou le GPS. `run-courier-app.sh` prend la vraie appli, sur un téléphone simulé.

```bash
bash tests/end-to-end/run-courier-app.sh
```

**Prérequis** : ceux de `run.sh`, GoodFood ouvert, Python 3, et un
[téléphone simulé](../../apps/courier-mobile/README.md#préparer-la-démonstration) allumé, en anglais (la langue d'un téléphone
neuf), avec [l'appli](../../apps/courier-mobile/README.md#installer-lappli-sans-la-construire). L'essai refuse un vrai téléphone.

| Course | Ce qu'elle prouve |
|---|---|
| La première : connexion, course acceptée, position autorisée, repas récupéré puis remis | L'appli, la page de Keycloak dans Chrome, le GPS du téléphone, la gateway et Delivery marchent ensemble |
| La seconde, réseau coupé : les deux étapes confirmées, l'appli arrêtée puis rouverte, le réseau rétabli | Une étape confirmée hors réseau n'est pas perdue (risque APP-16) |

À la fin, les deux commandes doivent être « livrées » pour la cliente aussi, et le journal du téléphone ne contenir ni jeton ni
code de connexion.

**Quand le jouer** (décision D-61 du [livret](../../docs/livret-scrum.md)) :

- **sur un PC, avant une démonstration**, et après un changement de l'appli ;
- **sur GitHub, tout seul, quand Dependabot propose une nouvelle version de Capacitor** :
  [`courier-phone.yml`](../../.github/workflows/courier-phone.yml). Son résultat se lit dans la PR. Rouge, il n'empêche pas la
  fusion : à la personne qui fusionne de le regarder. À la main, avec les images de `dev` :
  `gh workflow run courier-phone.yml --ref dev`.

**À savoir** :

- **Le code** est dans [`apps/courier-mobile/tests/`](../../apps/courier-mobile/tests), à côté de l'appli qu'il vérifie.
- **Un échec** affiche ce que montrait l'écran, et garde sa photo dans `apps/courier-mobile/test-results/phone/`.
- **Ce qu'il laisse** : deux commandes livrées dans la liste de `demo-client`. Les données de l'appli sont effacées au départ : le
  livreur doit se reconnecter.
- **Pas testés ici** : un jeton de courte durée, deux livreurs sur la même course, et un vrai téléphone.

## Lire le résultat

Pour `run.sh` et `run-courier-app.sh`, la dernière ligne dit « Essai au vert » ou « Essai au rouge ».

| Code de sortie | Sens |
|---|---|
| 0 | Tout ce qui est testé passe |
| 1 | Une étape a échoué, connexion comprise |
| 3 | Un contrôle de départ refuse : aucune commande n'est passée, « Rien n'a été modifié. » |

### Si l'essai ne démarre pas

| Message | À faire |
|---|---|
| « Le cluster … ne répond pas » | [Le démarrer](../../infra/minikube/README.md#démarrer) |
| « … ne se lisent pas » | Le cluster a répondu, puis cette lecture a raté : la raison est juste au-dessus. Relancer |
| « … n'est pas installé dans le cluster » | [Déployer GoodFood](../../infra/minikube/README.md#déployer) |
| « … n'a aucun pod prêt » | Attendre que ce service démarre, puis relancer. Sans lui, les messages des deux commandes attendraient dans RabbitMQ, et partiraient à son retour |
| « … tourne avec `PAYMENT_PROVIDER`=… » ou « `NOTIFICATION_PROVIDER`=… » | Un vrai prestataire est branché. Revenir au simulateur : relancer `bash infra/minikube/deploy-goodfood.sh`, sans option. Deux valeurs affichées : un ancien pod n'est pas encore parti, attendre puis relancer |
| « GoodFood ne répond pas à … » | Le tunnel est fermé, ou un autre programme tient le port 8080 : [Ouvrir GoodFood](../../infra/minikube/README.md#ouvrir-goodfood) |

### Si l'essai est au rouge

Il s'arrête au premier échec. Il affiche alors l'étape ratée, l'état des pods et, à partir de la première commande, ce qu'Order,
la Saga, Payment, Delivery et Notification ont écrit pendant le test. Exemple, quand la Saga ne comprend plus le message d'Order :

```text
ÉCHEC  commande payée : toujours PENDING_PAYMENT après 60 s

(les pods)

--- order-service, pendant ce test
info: OrderService.Messaging.OutboxPublisher[0]
      OrderPlaced publié : eventId …, commande 6f0c…, corrélation …

--- saga-orchestrator, pendant ce test
fail: SagaOrchestrator.Messaging.SagaEventConsumer[0]
      Message mis en DLQ (saga-orchestrator.events.dlq) : Enveloppe illisible ou incomplète.

--- payment-service, pendant ce test

--- delivery-service, pendant ce test

--- notification-service, pendant ce test
{…,"message":"E-mail simulé, rien n'est envoyé : …","orderId":"6f0c…",…}

Essai au rouge.
```

**Suivre la commande d'un service à l'autre, et chercher où elle s'arrête.** Ici, Order a envoyé son message, Notification l'a
compris, la Saga l'a mis de côté, et Payment n'a rien reçu : le défaut est entre Order et la Saga. Sur un cluster déjà utilisé, la
Saga écrit aussi à propos de commandes plus anciennes : ne regarder que les lignes qui parlent d'un message, ou de cette commande.

| Ce qu'on voit | Où chercher |
|---|---|
| « ÉCHEC  connexion de demo-client », ou de demo-livreur | La raison est juste au-dessus, avec « Rien n'a été modifié. » : aucune commande n'est encore passée. Les comptes : [`infra/keycloak/`](../../infra/keycloak/README.md#les-comptes-de-démonstration) |
| « carte : aucun plat disponible à plus de … », ou « 201 et un identifiant attendus, réponse … » | Le code de la réponse : [les erreurs de la gateway](../../gateway/spring-cloud-gateway/README.md#erreurs). `000` : personne n'a répondu, le tunnel est peut-être fermé. `200` pour la carte : elle n'a plus de plat au bon prix. Les journaux de Catalog et de la gateway ne s'affichent pas ici : les lire avec la commande donnée sous ce tableau |
| « commande payée : CANCELLED » | Le journal de Payment : `DECLINED`, le paiement est refusé ; `UNAVAILABLE`, le simulateur a fait comme s'il ne répondait pas |
| « commande annulée : toujours DELIVERY_PENDING », ou « pas de DECLINED » | Les seuils du simulateur ont changé : [`mock_provider.py`](../../services/payment-service/src/payments/mock_provider.py) |
| « mission de livraison : aucune … » | Réponse `404` : Delivery n'a pas reçu la demande, ou ne l'a pas comprise. Comparer les journaux de la Saga et de Delivery. `503` : Delivery ou sa base, MongoDB, ne répond pas |
| « mission acceptée … », « repas récupéré … », « repas remis … » ou « trajet du livreur … : 200 … attendu » | Le champ `code` de la réponse, ou les [erreurs de la gateway](../../gateway/spring-cloud-gateway/README.md#erreurs) |
| « position du livreur : 204 attendu » | Réponse `400` : la position est illisible, ou datée de plus d'une minute après l'heure du cluster. L'horloge du poste avance peut-être |
| « suivi en direct : … puis … attendus » | Seulement la première position : le flux est ouvert, mais il ne transmet plus rien. Seulement la seconde : il a mis plus de 8 secondes à s'ouvrir, relancer une fois. Aucune : le code de la réponse, puis le journal de Delivery, qui dit si sa base a coupé le flux |
| « commande en livraison » ou « commande livrée … : toujours … » | Delivery a changé la mission, mais son message n'est pas allé jusqu'à Order. Pour `DELIVERED`, il passe par la Saga |
| « suivi dans les journaux : … » | Ce service a perdu l'identifiant de suivi, ou ne l'écrit plus. Il arrive par l'en-tête `X-Correlation-Id`, puis dans l'enveloppe des messages (`correlationId`). Order est nommé, juste après une forte charge : relancer. Son journal grossit vite, et `kubectl logs` ne lit que le dernier fichier, commencé à chaque fois que le précédent atteint 10 Mio |
| « e-mail simulé « … » : rien pour la commande … » | Le journal de Notification, affiché en dernier. « Échec du traitement » ou « Message mis en DLQ » : la raison est à côté. Rien pour cette commande : le message d'Order ou de Delivery n'est pas arrivé. Un e-mail y est pourtant : son objet a changé |
| « Message mis en DLQ » | Ce service ne comprend pas un message, ou n'a pas pu le traiter. Comparer ce qu'il attend avec le [contrat du message](../../apis/events/README.md) |
| « Publication de l'outbox impossible » | Ce service ne joint plus RabbitMQ, ou sa base : la ligne d'après donne l'erreur. Regarder le pod `rabbitmq-0`, puis celui de sa base, dans la liste |
| « Journal illisible. » | Ce service n'a plus de pod : regarder la liste des pods, puis [Si le déploiement échoue](../../infra/minikube/README.md#si-le-déploiement-échoue) |
| Un échec sur la toute première réponse, juste après une installation | Relancer une fois : un service qui vient de démarrer peut répondre trop tard. Si cela recommence, c'est un défaut |

Les requêtes SQL, les appels d'Order à Catalog et les lignes répétées sont retirés de ces journaux. Pour tout lire :
`kubectl logs -n <namespace> deployment/<release>-<service>`, avec les noms donnés dans
[`infra/minikube/`](../../infra/minikube/README.md).

## Ce que l'essai laisse derrière lui

Dans la CD, rien : son cluster est jeté. Sur un poste, le script n'efface rien. Il reste :

- **deux commandes de plus** dans la liste de `demo-client`, une livrée et une annulée. Jouer l'essai d'abord, préparer les
  commandes à montrer ensuite ;
- **une mission livrée** au nom de `demo-livreur`, avec ses deux positions ;
- **après un essai au rouge, peut-être une mission en cours** au nom de `demo-livreur`. Elle reste dans sa liste, sans gêner
  l'essai suivant. Deux heures après, la Saga demande de traiter sa commande à la main ;
- **si Notification est [éteinte](../../infra/minikube/README.md#éteindre-notification) après avoir déjà tourné sur ce cluster**, les
  messages des deux commandes dans sa file. Rallumée sans option, elle les donne au simulateur, et rien ne part. Rallumée avec
  Mailjet, elle envoie trois vrais e-mails, à la seule adresse de démonstration.

Vu le 28/12/2026 sur un cluster jetable, sauf ce que fait Notification de ces messages une fois rallumée, lu dans le code.

## Limites

- **Sur un poste, trois commandes viennent avant celle-ci** : le cluster, l'installation, puis l'ouverture. Elles servent à toute
  démonstration. Seule la CD fait tout avec une commande.
- **Pas encore essayé sous Windows ni macOS.**
- **L'essai lit des textes dans les journaux** : l'objet des deux e-mails, écrit par Notification, `DECLINED`, écrit par Payment,
  et `POST /orders 201`, écrit par la gateway. Chaque service qui traite la commande doit aussi écrire son numéro et
  l'identifiant de suivi sur une même ligne. Changer cela met l'essai au rouge (dette DL-32 du livret).
- **Le journal de la CD est public.** Au rouge, on y lit les identifiants des commandes et des messages, et les erreurs des
  services. Un service ne doit donc jamais écrire un jeton, un mot de passe ou une adresse dans son journal.
