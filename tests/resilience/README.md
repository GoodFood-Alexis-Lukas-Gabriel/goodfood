# Les pannes provoquées : que devient une commande quand un service tombe ?

Un service qui s'arrête ne doit ni perdre une commande, ni la faire payer deux fois. Ce script provoque la panne dans le
GoodFood installé, puis contrôle que tout revient. Une panne, une scène. Ce sont les mêmes sur un poste, devant un jury et dans
la CD (décision D-55 du [livret](../../docs/livret-scrum.md)).

**Pour l'instant, les scènes suivent une commande jusqu'au paiement.** La livraison et l'état final de la commande ne sont pas
contrôlés : Delivery, qui gère les livraisons, n'est pas encore dans `dev` (limite DL-55 du livret).

Les services qui jouent dans ces scènes :

| Service | Son rôle |
|---|---|
| Gateway | La porte d'entrée |
| Keycloak | Le serveur de connexion |
| Catalog | Donne les cartes |
| Order | Enregistre les commandes |
| Saga | Enchaîne les étapes d'une commande ([son déroulé](../../docs/saga-state-machine.md)) |
| Payment | Fait payer la commande, ici avec un simulateur |
| RabbitMQ | Porte les messages |

## Préparer

1. [Démarrer le cluster](../../infra/minikube/README.md#démarrer), [déployer GoodFood](../../infra/minikube/README.md#déployer),
   puis [l'ouvrir](../../infra/minikube/README.md#ouvrir-goodfood). Garder ce terminal ouvert.
2. Vérifier que personne d'autre ne s'en sert : les scènes coupent GoodFood pour tout le monde. Ne pas jouer le
   [test de charge](../performance/README.md) en même temps.
3. Devant un jury, jouer cet essai **avant** d'ouvrir le site et de préparer les commandes à montrer. La dernière scène
   déconnecte tout le monde, et un essai complet passe 43 commandes ([ce qu'il laisse](#ce-que-lessai-laisse-derrière-lui)).

Les outils sont ceux du déploiement : rien de plus à installer. L'essai refuse de partir si un vrai prestataire est branché,
Stripe pour les paiements ou Mailjet pour les e-mails.

## Lancer

Dans un autre terminal, à la racine du dépôt (Git Bash sous Windows) :

```bash
bash tests/resilience/run-failures.sh               # les six scènes
bash tests/resilience/run-failures.sh redelivery    # une seule
```

| Scène | La panne | La phrase à dire |
|---|---|---|
| `order-pod` | Order est arrêté pendant que 20 commandes partent | « Kubernetes relance Order, le client renvoie sa commande, et chacune est enregistrée et payée. Aucune perdue, aucune en double. » |
| `redelivery` | La Saga est arrêtée juste après avoir écrit une commande | « RabbitMQ renvoie le même message. La Saga le reconnaît : un seul paiement est demandé. » |
| `rabbitmq` | RabbitMQ est arrêté pendant que 20 commandes partent | « On peut encore commander. Order garde ses messages, et les envoie quand RabbitMQ revient. » |
| `gateway` | La gateway est arrêtée | « Sans la gateway, plus rien ne répond. Kubernetes la relance, et le service revient tout seul. » |
| `exposure` | Aucune | « De l'extérieur, une seule porte est ouverte, la gateway. Ni les bases, ni RabbitMQ, ni les services ne répondent. » |
| `keycloak` | Keycloak est éteint, puis rallumé | « Une personne déjà connectée commande encore. Une nouvelle connexion est refusée, jusqu'au retour de Keycloak. » |

Elles se jouent dans cet ordre. Les six durent environ 1 min 15 s sur un PC et 2 minutes dans la CD. Voici l'écran d'une scène,
dans la CD du 28/12/2026 (numéro de commande raccourci) :

```text
== redelivery : la Saga meurt après avoir écrit, avant d'avoir accusé réception
ok     la Saga lit sa file
ok     commande 01a2bafc… passée, reçue par la Saga : écrite, pas acquittée
ok     Saga tuée 2 s après la commande, nouveau pod prêt en 4 s
ok     RabbitMQ a relivré le message : +1
ok     le nouveau pod l'a reconnu : 0 appliqué, 1 déjà fait
ok     un seul paiement demandé, un seul accepté ; commande PAID
```

### Dans la CD

`cd.yml` joue les six scènes après chaque déploiement, à l'étape « Break services and check that they recover ». Une scène au
rouge met la CD au rouge. Pour les jouer sans cluster sur son poste :

```bash
gh workflow run cd.yml --ref <branche>
```

## Ce que prouve chaque scène

### `order-pod` : un pod redémarre en plein flux

Un client passe 20 commandes, une par demi-seconde. Dès que la cinquième est acceptée, le script arrête Order. L'envoi en cours
échoue, puis les suivants passent. Chaque commande porte une clé ; le client la renvoie avec **la même clé** jusqu'à ce qu'elle
passe.

Le nouveau pod est prêt en 2 à 5 secondes. L'écran n'avance ensuite plus pendant 8 secondes environ : le client passe les
commandes qui restent.

La scène est verte si au moins un envoi a été refusé après l'arrêt (sinon, la panne n'a rien montré), si 20 commandes demandées
donnent 20 commandes en base et 20 payées, et si Order n'a plus aucun message à envoyer.

### `redelivery` : RabbitMQ livre deux fois le même message

RabbitMQ garde un message jusqu'à ce que le service réponde « c'est fait » : c'est l'accusé de réception. La Saga écrit d'abord
dans sa base, puis répond. Si elle meurt entre les deux, RabbitMQ livre le même message au nouveau pod. Traité une seconde fois,
il pourrait demander un second paiement.

Cet instant est trop court pour qu'on le vise. Le script le fait durer :

1. il demande à la base de la Saga d'attendre une copie de secours, qui n'existe pas ;
2. un client commande. La Saga écrit, mais sa base ne lui répond pas : elle ne peut donc pas accuser réception ;
3. le script vérifie que c'est écrit et pas acquitté, puis arrête la Saga, 20 secondes au plus après la commande ;
4. il rend la base, et attend le nouveau pod.

**La preuve est la réunion de trois faits** : l'ancien pod avait écrit ; RabbitMQ a compté une relivraison de plus ; le nouveau
pod a répondu « déjà fait ». Le script contrôle ensuite qu'un seul paiement a été demandé, un seul accepté, et que la commande
est payée.

Pourquoi 20 secondes : au bout de 30, la Saga n'attend plus sa base, et finit par accuser réception. Il n'y aurait plus de
seconde livraison à montrer ([la recherche](../../docs/recherches/rabbitmq-dotnet.md#montrer-une-relivraison)).

### `rabbitmq` : plus aucun message ne circule

De nouveau 20 commandes, mais c'est RabbitMQ qui s'arrête. Ici, **aucune commande ne doit être refusée** : Order les garde dans
sa base et envoie ses messages au retour (limite DL-33 du livret). La scène est verte si au moins une commande a été acceptée
pendant l'arrêt, si chaque file a de nouveau un lecteur, et si les 20 commandes finissent payées.

Au-delà de 90 secondes sans RabbitMQ, la Saga annule une commande qui attend son paiement. C'est voulu (décision D-28), mais la
scène serait alors au rouge.

### `gateway` : la porte d'entrée tombe

Le script lit la liste des restaurants toutes les demi-secondes, et arrête la gateway. Il affiche le nombre d'appels ratés et la
durée de la coupure. La scène est verte si les appels passaient avant, échouent pendant, et passent de nouveau avec un pod neuf.

Au repos, il n'y a qu'une gateway : pendant qu'elle redémarre, tout GoodFood est coupé. L'équipe l'a accepté pour le POC.

### `exposure` : une seule porte ouverte

Le script regarde d'abord ce que Kubernetes montre à l'extérieur : seule la gateway doit y être. Il frappe ensuite à l'adresse du
cluster, depuis un conteneur posé juste à côté : à chaque port que déclarent les pods et les Services de GoodFood, et aux deux
que RabbitMQ ouvre sans les déclarer, sa console (15672) et ses mesures (15692). La gateway doit répondre ; les services, les
bases, Keycloak et RabbitMQ doivent être fermés. La console de Keycloak ne s'ouvre pas non plus par la gateway : `401` sans jeton,
`404` avec.

L'API de Kubernetes et le SSH du nœud répondent sur la même adresse. Ils servent à administrer le cluster, ce ne sont pas des
portes de GoodFood.

### `keycloak` : le serveur de connexion est éteint

Le script prend un jeton, passe une commande, puis éteint Keycloak. La scène est verte si le même jeton commande encore (`201`),
si la page de connexion répond `503`, si les deux commandes sont payées, et si une connexion complète réussit au retour.

Les services lisent les clés de Keycloak à leur première requête, puis les gardent : c'est ce qui permet de vérifier un jeton
sans lui. Un jeton dure 5 minutes. Au-delà, il en faut un neuf, donc Keycloak.

## Se reconnecter après la scène `keycloak`

Keycloak oublie qui était connecté quand il redémarre (limite DL-40 du livret). Chaque personne retape donc son mot de passe, une
fois. Les noms et le mot de passe : [les comptes de démonstration](../../infra/keycloak/README.md#les-comptes-de-démonstration).
Ils ne changent pas. Un compte ou un réglage ajouté à la main dans sa console, lui, disparaît.

## Lire le résultat

Chaque contrôle écrit `ok` ou `ÉCHEC`. La dernière ligne dit « Essai au vert » ou « Essai au rouge ».

| Code de sortie | Sens |
|---|---|
| 0 | Toutes les scènes jouées sont vertes |
| 1 | Une scène au moins est au rouge, ou ce qu'un essai coupé avait laissé n'a pas pu être réparé |
| 3 | Un contrôle de départ refuse : aucune panne n'est provoquée, « Rien n'a été modifié. » |
| 130 | Arrêté par Ctrl-C, ou par son terminal qui se ferme |

Un refus au départ dit quoi faire. La plupart de ces messages sont expliqués avec le
[test de parcours complet](../end-to-end/README.md#si-lessai-ne-démarre-pas), qui fait presque les mêmes contrôles. Une différence :
ici, Notification doit être installée et prête, car la scène `rabbitmq` contrôle que chaque file a de nouveau son lecteur.

Arrêté par Ctrl-C, ou quand on ferme son terminal, le script rend quand même la base de la Saga et rallume Keycloak avant de
finir. S'il est tué d'un coup (`kill -9`, PC qui s'éteint), il ne le peut pas : **le lancement suivant répare d'abord**, et dit ce
qu'il a réparé.

### Si l'essai est au rouge

Un `ÉCHEC` n'arrête pas les scènes suivantes, et la dernière ligne nomme les scènes ratées. Chacune affiche aussitôt ce qui
s'est passé depuis son début :

- l'état des pods ;
- les journaux d'Order, de la Saga et de Payment ; celui de la gateway pour `gateway`, aucun pour `exposure`. Un pod arrêté
  emporte le sien : pour ce service, on ne lit que le journal du nouveau pod ;
- les alertes de RabbitMQ (`[warning]` et `[error]`), pour `order-pod`, `redelivery` et `rabbitmq` ;
- les commandes pas payées, avec leur statut, pour les deux scènes à 20 commandes.

| Ce qu'on voit | Ce que cela veut dire |
|---|---|
| « trop lent : … s, 20 au plus ; relancer la scène » | Le poste est trop occupé pour arrêter la Saga à temps. Fermer ce qui tourne, puis relancer cette seule scène. Si cela recommence, le message n'arrive pas à la Saga : lire le journal d'Order, puis celui de la Saga |
| « 7 commandes sur 20 acceptées, dernière réponse 503 » | Le nouveau pod est prêt, mais des commandes ne passent toujours pas : lire le journal d'Order. `000` : personne n'a répondu, le tunnel est peut-être fermé. Un code en `4…` : la commande ou le jeton est refusé, ce n'est pas la panne |
| La même ligne, avec « avant toute panne » | GoodFood ne marchait déjà pas. Jouer d'abord le [test de parcours complet](../end-to-end/README.md) |
| « … n'a pas de nouveau pod prêt après 180 s » | Kubernetes n'a pas relancé ce service, ou il ne démarre pas : [Si le déploiement échoue](../../infra/minikube/README.md#si-le-déploiement-échoue) |
| « GoodFood ne répond pas de nouveau ; … » pendant `gateway` | La nouvelle gateway est prête, mais les appels ne passent toujours pas : lire son journal |
| « 0 envois refusés » pendant `order-pod`, ou « 0 appels ratés » pendant `gateway` | Le service est revenu entre deux envois : la panne n'a rien montré. Relancer la scène |
| « envois refusés : 3 » pendant `rabbitmq` | Sans RabbitMQ, Order a refusé des commandes au lieu de garder ses messages : lire son journal |
| Des commandes en `PENDING_PAYMENT` | Leur message s'est arrêté en route. Suivre la commande dans les journaux : Order, puis la Saga, puis Payment. Si le service arrêté n'en parle pas, l'ancien pod l'a peut-être traitée |
| Des commandes en `CANCELLED` | La Saga a attendu le paiement plus de 90 secondes : RabbitMQ est revenu trop tard, ou Payment ne répond pas. Ou bien le paiement est refusé : le journal de Payment le dit |
| « la file saga-orchestrator.events n'est toujours pas vide après 120 s » | La Saga a encore des messages à traiter : lire son journal, puis relancer la scène |
| « toujours sans lecteur après 120 s : … » | Le service qui lit cette file ne s'est pas reconnecté à RabbitMQ. Le début du nom de la file est le sien |
| « la gateway ne répond pas sur `<adresse>:<port>`, les refus suivants ne prouvent rien » | Le conteneur ne joint pas le cluster. Les autres portes semblent alors fermées, à tort |
| Une porte ouverte en plus de la gateway | Le chart de ce service, ou d'une base, l'expose. Son `Service` doit rester en `ClusterIP` |
| « Essai au rouge : arrêté pendant la scène … » | Une commande du script a échoué, par exemple parce que le cluster ne répond plus. La raison est plus haut. Les scènes suivantes ne sont pas jouées |
| « saga-db n'est pas rendue. … » ou « Keycloak est resté arrêté. … » | [Remettre à la main](#remettre-à-la-main) |

## Remettre à la main

**D'abord, relancer le script** : il répare avant de jouer. Une seule scène suffit, par exemple `exposure`, qui n'arrête rien.
S'il ne peut pas partir, coller ces commandes, après
[les lignes qui définissent `cluster_kubectl`](../../infra/data/README.md#avant-de-lancer-les-commandes-suivantes).

**Plus aucune commande n'avance, même quand la Saga redémarre** : sa base attend encore la copie de secours. La rendre :

```bash
cluster_kubectl exec statefulset/saga-db -- \
  sh -c 'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" -c "ALTER SYSTEM RESET synchronous_standby_names" -c "SELECT pg_reload_conf()"'
```

Pour vérifier, cette commande doit rendre une ligne vide :

```bash
cluster_kubectl exec statefulset/saga-db -- \
  sh -c 'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" --tuples-only -c "SHOW synchronous_standby_names"'
```

**Personne ne peut se connecter, et Keycloak n'a aucun pod** : le rallumer.

```bash
cluster_kubectl scale "deployment/$GOODFOOD_RELEASE-keycloak" --replicas=1
cluster_kubectl rollout status "deployment/$GOODFOOD_RELEASE-keycloak"
```

## Ce que l'essai laisse derrière lui

Dans la CD, rien : son cluster est jeté. Sur un poste, un essai complet laisse :

- **43 commandes de plus** au compte `demo-client`. Sa liste n'en montre que 50 : préparer les commandes à montrer après l'essai ;
- **ces commandes à reprendre à la main, tant que Delivery n'est pas installé.** Environ 90 secondes après chacune, la Saga
  renonce à demander sa livraison. Si la supervision est installée, la tuile
  [« Commandes à reprendre à la main »](../../infra/monitoring/README.md#quand-une-tuile-est-rouge) devient rouge pendant
  15 minutes. Attendre 20 minutes avant de montrer Grafana ;
- **jusqu'à trois demandes de livraison par commande**, en attente dans la base de la Saga. Avant la première installation de
  Delivery, [vider `saga-db`](../../infra/data/README.md#vider-une-base) : sinon, elles créeraient des missions que personne
  n'attend ;
- **des pods neufs**, et un Keycloak qui a oublié qui était connecté.

Si le script est tué d'un coup pendant `order-pod` ou `rabbitmq`, ses commandes continuent de partir, 4 minutes au plus.

## Limites

Ce que les scènes ne montrent pas, parce que le POC ne le fait pas (limite DL-55 du livret) :

- **la suite d'une commande payée** : la livraison et son état final, tant que Delivery manque ;
- **un service qui continue pendant la panne** : au repos, chacun n'a qu'un pod. Le service arrêté revient, mais il s'interrompt
  d'abord ; si c'est la gateway, tout GoodFood s'interrompt avec elle ;
- **la perte du nœud** : Minikube n'en a qu'un, et RabbitMQ n'a pas de copie ;
- **un seul e-mail par commande** : Notification, qui les envoie, peut traiter deux fois le même message après un redémarrage
  (limite DL-45).

Ce que ce script ne joue pas encore : Delivery arrêté, Payment très lent, la base d'Order arrêtée, Notification arrêtée, Redis
arrêté (il garde les cartes de Catalog en mémoire), et les alertes de la supervision pendant une panne.

Sur l'essai lui-même :

- **Joué sur un seul PC, sous Linux, et dans la CD.** Pas encore essayé sous Windows ni macOS.
- **Le journal de la CD est public.** Au rouge, on y lit les identifiants des commandes et des messages, et les erreurs des
  services. Un service ne doit donc jamais écrire un jeton, un mot de passe ou une adresse dans son journal.
