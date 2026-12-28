# Le pic de midi : le test de charge

Il est midi, tout le monde regarde la carte et commande. Ce test joue ce moment sur le GoodFood installé dans Minikube,
et contrôle quatre choses : aucune requête n'échoue, chaque commande est payée une seule fois, les réponses restent rapides, et
Kubernetes ajoute des copies de Catalog, puis les retire quand le calme revient (décisions D-50 et D-52 du
[livret](../../docs/livret-scrum.md)).

L'outil est [k6](https://grafana.com/docs/k6/), dans un conteneur : il n'y a rien à installer. Pourquoi lui :
[la recherche](../../docs/recherches/load-testing-tools.md).

## Lancer

Le cluster doit tourner, avec GoodFood installé ([`infra/minikube/`](../../infra/minikube/README.md)). Le tunnel n'est pas
nécessaire. Depuis la racine du dépôt :

```bash
bash tests/performance/run-lunch-peak.sh
```

**Avant une démonstration, jouer la charge d'abord, préparer les commandes à montrer ensuite.** Un essai complet passe
environ 660 commandes avec le compte `demo-client`, et la liste de ses commandes n'en montre que 50 : une commande passée
avant l'essai n'y est plus. Ce premier essai met aussi Catalog en route : juste après un démarrage du cluster, le début du pic
peut être plus lent. Ne plus arrêter le cluster ensuite. `--short` envoie trop peu de requêtes pour cela. Tant que Delivery
n'est pas installé, attendre 20 minutes après l'essai avant de montrer Grafana :
[une tuile reste rouge](#ce-que-lessai-laisse-derrière-lui).

L'essai complet dure 5 min 30. Le script attend ensuite la fin des paiements, 2 minutes au plus, puis que Catalog et la gateway
reviennent à une copie, 5 minutes au plus. Avec `--short`, il dure 20 secondes et passe une vingtaine de commandes, dont le
script attend aussi le paiement : c'est ce que la CD joue après chaque déploiement. Son cluster est trop petit pour des copies
de plus, et ses temps de réponse n'ont pas de limite : seuls les requêtes en échec et les paiements comptent.

**Aujourd'hui, l'essai complet finit au rouge, avec le code 4**, même quand tout va bien : depuis que Catalog garde ses cartes en
cache, ce pic ne lui demande plus de copie. Voir les [limites](#limites) (GF-116).

**Pendant l'essai**, trois écrans à montrer :

- le tableau de bord de GoodFood dans [Grafana](../../infra/monitoring/README.md#ouvrir-grafana), s'il est installé : les
  requêtes, les temps de réponse et les copies, vus du cluster ;
- les courbes de k6, sur <http://localhost:5665>. **Fermer cette page à la fin** : k6 l'attend pour finir ;
- les copies, dans un autre terminal : `kubectl get hpa -n <namespace> --watch`. Comment les lire :
  [Voir les copies s'ajouter](../../infra/minikube/README.md#voir-les-copies-sajouter).

## Ce que joue la charge

Elle est écrite en haut de [`lunch-peak.js`](lunch-peak.js) (`LOADS`).

| | Essai complet | `--short` |
|---|---|---|
| Visiteurs qui lisent la carte, dix fois par visite | La montée, 40 s ; le pic, 2 minutes à 100 visites par seconde ; puis le calme, à 2 par seconde | 2 visites par seconde |
| Visiteurs qui commandent | 2 par seconde, du début à la fin | 1 par seconde |

- **Chaque commande part deux fois en même temps**, avec la même clé, comme un double clic : Order doit en créer une seule, et
  rendre la même aux deux envois.
- **Les visiteurs se connectent comme sur le site** : la page de Keycloak, le mot de passe, puis un jeton que chacun
  renouvelle.
- **La mise en route ne compte pas** : une connexion, une lecture et une commande passent d'abord, avec quelques essais, le
  temps que des services tout juste installés répondent vite.

## Lire le résultat

La dernière ligne dit « Essai au vert » ou « Essai au rouge ».

| Ce qui met l'essai au rouge | Code de sortie |
|---|---|
| Une requête en échec, une commande refusée, ou créée deux fois | 99, celui de k6 |
| Essai complet : plus de 5 % des réponses en plus d'une seconde, la carte et les commandes comptées à part | 99, celui de k6 |
| Une commande pas payée, payée plusieurs fois ou payée pour rien ([les verdicts](#les-paiements)), ou un contrôle des paiements qui n'a pas pu se faire | 5 |
| Essai complet : Catalog ne passe pas à plusieurs copies prêtes, ou ne revient pas à une seule | 4 |
| La mise en route échoue, ou dure plus de 5 minutes : la charge n'est pas partie | 107 ou 100, ceux de k6 |
| Docker ne peut pas lancer k6 | 125, celui de Docker |

Un contrôle de départ peut aussi refuser, avec le code 3 : rien n'a alors été lancé.

**Les temps de réponse s'affichent toujours**, au rouge comme au vert. Une ligne « TROP LENT » dit ce qui a dépassé la limite.
Pour comparer : 95 % des réponses arrivent en 1 ms pour la carte, que Catalog garde en cache, et en 10 ms pour une commande
([mesures du 28/12/2026](../../docs/recherches/load-testing-tools.md#avec-la-saga-et-le-cache-de-catalog-28122026)).

**Les visites et commandes pas parties**, faute de visiteur libre, s'affichent sans mettre l'essai au rouge. Au-dessus de zéro,
la charge a été un peu plus faible que prévu.

Les preuves sont dans `tests/performance/results/`. Ce dossier n'entre pas dans Git, et chaque essai le remplace : copier
ailleurs ce qui doit être gardé.

| Fichier | Contenu |
|---|---|
| `report.html` | Les courbes, à ouvrir dans un navigateur |
| `copies.txt` | Une ligne toutes les 3 secondes environ : l'heure (UTC), les copies prêtes de Catalog, celles de la gateway |
| `payments.txt` | Une ligne par commande de l'essai : son identifiant, son statut chez Order, le nombre de paiements acceptés, leur fournisseur (`-` si Payment ne connaît pas la commande), puis le [verdict](#les-paiements). Absent quand le contrôle n'a pas pu se faire, ou quand la charge n'est pas partie |
| `summary.json` | Toutes les mesures de k6, et l'heure où la charge est partie (`loadStartedAt`). Le pic commence 40 secondes après |

### Les paiements

Une fois la charge finie, le script lit les commandes dans la base d'Order et leurs paiements dans celle de Payment. Ce contrôle
passe si toutes les commandes sont `payée-une-fois`, et s'il y en a au moins autant que k6 en a compté. Sinon, dix lignes
fautives au plus s'affichent ; elles sont toutes dans `payments.txt`.

| Verdict | Ce qui s'est passé | Où chercher |
|---|---|---|
| `payée-une-fois` | Un seul paiement accepté, par le Mock, notre simulateur de paiement, et Order le sait. C'est le seul bon cas. | — |
| `pas-payée` | Aucun paiement accepté dans la base du cluster. La commande attend encore (`PENDING_PAYMENT`), ou elle est annulée (`CANCELLED`) : paiement refusé, ou trois demandes sans réponse. Si elle est `PAID`, un Payment lancé hors du cluster a répondu à la place du nôtre. | Le journal de la Saga, qui demande le paiement et écrit chaque nouvel essai et chaque annulation. Puis celui de Payment. Pour `PAID` : arrêter ce Payment ([limites](#limites)). |
| `payée-plusieurs-fois` | Plusieurs paiements acceptés : le client est débité plusieurs fois. | La table `payments` : elle doit refuser un second paiement pour la même commande ([`models.py`](../../services/payment-service/src/payments/models.py), `order_id`). |
| `payée-sans-suite` | Payée, mais Order attend encore le paiement, ou a annulé la commande : le client est débité pour rien. | Le journal d'Order, puis celui de la Saga. |
| `hors-du-mock` | Payée par un autre fournisseur que le Mock. | Le réglage `PAYMENT_PROVIDER` de Payment : il a changé pendant l'essai. |

## Si l'essai s'arrête

| Message | À faire |
|---|---|
| « … n'est pas installé dans le cluster » | Installer GoodFood : `bash infra/minikube/deploy-goodfood.sh`. |
| « La charge n'accepte que « mock » » | Les e-mails ou les paiements passent par un vrai fournisseur, et chaque commande l'appellerait. Relancer `deploy-goodfood.sh` sans option pour revenir au simulateur. |
| Le même message, avec deux valeurs : « … tourne avec …=mock, stripe » | Deux pods du service n'ont pas le même réglage : un ancien n'est pas encore parti. Attendre une minute, puis relancer. S'il est toujours là, le nouveau n'arrive pas à démarrer : relancer `deploy-goodfood.sh` sans option, et suivre [« Si le déploiement échoue »](../../infra/minikube/README.md#si-le-déploiement-échoue). |
| « … n'a aucun pod prêt » | Attendre que ce service démarre, puis relancer. Sans la Saga ou Payment, aucune commande n'est payée. Sans Notification, les messages attendraient dans RabbitMQ, et partiraient à son retour. |
| « catalog-service a déjà … copies prêtes » | L'essai précédent vient de finir, ou une charge tourne encore. Attendre qu'il n'en reste qu'une, visible avec `kubectl get hpa -n <namespace>`. |
| « Un conteneur tient déjà le port 5665 » | Un autre essai tourne : attendre sa fin, ou arrêter son conteneur (`docker ps` donne son nom). |
| « address already in use » | Un programme, hors de Docker, occupe le port 5665 : le fermer. |
| « Mise en route, essai … » | Rien : le script recommence tout seul, cinq fois au plus. |
| « TROP LENT » | Fermer ce qui occupe le PC, puis rejouer l'essai. S'il est encore trop lent, chercher ce qui a changé dans le service nommé, sa base ou la gateway. |
| « pas de réponse (erreur … de k6) » | Chercher ce numéro dans [la liste de k6](https://grafana.com/docs/k6/v2.4.x/javascript-api/error-codes/). |
| « chaque commande devait être payée une seule fois » | Lire le verdict des lignes affichées au-dessus, puis chercher où dit [le tableau des paiements](#les-paiements). Aucune ligne affichée : il manque des commandes dans la base d'Order, k6 en a compté plus. |
| « les paiements n'ont pas été contrôlés » | On ne sait pas s'ils sont bons. La raison est affichée plus haut : c'est l'un des deux messages suivants. |
| « La base … ne se lit pas » | Rien si l'essai continue : le script recommence tout seul. S'il finit au rouge, attendre que `order-db-0` ou `payment-db-0` soit prêt, puis relancer. |
| « summary.json ne donne pas l'heure de départ de la charge » | Le fichier de mesures de k6 manque, ou il est coupé. Relancer l'essai. |

## Ce que l'essai laisse derrière lui

Le script n'efface rien : il effacerait aussi les commandes préparées à la main. Après un essai complet, le cluster garde :

- **environ 660 commandes payées** de `demo-client`, et autant de paiements du Mock ;
- **autant de commandes à reprendre à la main, tant que Delivery n'est pas installé.** Une fois la commande payée, la Saga demande
  trois fois une livraison, sans réponse. Le contrôle des paiements passe quand même. Dans Grafana, la tuile « Commandes à
  reprendre à la main » devient rouge pendant l'essai, et s'éteint 15 minutes après le dernier cas ;
- **jusqu'à trois demandes de livraison par commande**, qui attendent dans la base de la Saga. Elles partiraient toutes le jour où
  Delivery s'installe. Avant cette première installation, vider `saga-db`
  ([Vider une base](../../infra/data/README.md#vider-une-base)) : la Saga oublie alors toutes les commandes, même celles en cours.

Vu le 28/12/2026 sur un cluster jetable : 662 commandes payées, toutes à reprendre à la main 97 secondes plus tard au plus, et
trois demandes de livraison en attente pour chacune.

## Limites

- **Le pic ne montre plus de copie de Catalog.** Avec son cache, Catalog prend 324m de processeur au plus, et une copie de plus
  part à 400m. La gateway, elle, passe toujours à deux copies, puis revient à une. Ce que l'essai doit montrer est à décider
  (GF-116) : d'ici là, son code 4 dit seulement que Catalog n'a pas eu besoin d'aide.
- **Le contrôle des simulateurs ne regarde que le cluster, et seulement au départ.** Il lit le réglage de chaque pod. Un service
  lancé à la main sur le PC, et branché sur le RabbitMQ du cluster, n'est pas vu : l'arrêter avant l'essai. Notification pourrait
  envoyer de vrais e-mails. Payment ne se voit qu'après coup : ses commandes sont `PAID` et `pas-payée`, car leur paiement est
  dans une autre base.
- **Un second paiement arrivé après la lecture des bases n'est pas vu.** Aujourd'hui, la base de Payment le refuse.
- **Une lecture de base qui ne finirait jamais bloquerait le script** : ses limites de temps se regardent entre deux lectures.
  L'arrêter avec Ctrl+C, ou annuler le run de la CD.
- **k6 partage le PC avec le cluster.** Il est limité à un processeur ; un PC déjà occupé fausse les temps de réponse.
- **Le test se joue sous Linux seulement**, comme la machine où l'on déploierait (choix du 27/12/2026). Pour essayer GoodFood sous
  Windows, il n'est pas nécessaire : [`infra/minikube/`](../../infra/minikube/README.md) suffit.
- **Rien ne suit la version de k6**, écrite en haut du lanceur (`K6_IMAGE`) : la monter à la main.
