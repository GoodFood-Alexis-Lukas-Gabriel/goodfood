# Le pic de midi : le test de charge

Il est midi, tout le monde regarde la carte et commande. Ce test joue ce moment sur le GoodFood installé dans Minikube,
et contrôle trois choses : aucune requête n'échoue, les réponses restent rapides, et Kubernetes ajoute des copies de Catalog,
puis les retire quand le calme revient (décisions D-50 et D-52 du [livret](../../docs/livret-scrum.md)).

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
peut être plus lent. Ne plus arrêter le cluster ensuite. `--short` envoie trop peu de requêtes pour cela.

L'essai complet dure 5 min 30, puis le script attend que Catalog et la gateway reviennent à une copie, 5 minutes au plus.
Avec `--short`, il dure 20 secondes et passe une vingtaine de commandes : c'est ce que la CD joue après chaque déploiement.
Son cluster est trop petit pour des copies de plus, et ses temps de réponse n'ont été mesurés qu'une fois : seules les requêtes
en échec comptent.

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
| Essai complet : Catalog ne passe pas à plusieurs copies prêtes, ou ne revient pas à une seule | 4 |
| La mise en route échoue, ou dure plus de 5 minutes : la charge n'est pas partie | 107 ou 100, ceux de k6 |
| Docker ne peut pas lancer k6 | 125, celui de Docker |

Un contrôle de départ peut aussi refuser, avec le code 3 : rien n'a alors été lancé.

**Les temps de réponse s'affichent toujours**, au rouge comme au vert. Une ligne « TROP LENT » dit ce qui a dépassé la limite.
Pour comparer : 95 % des réponses arrivent en 10 ms pour la carte et 17 ms pour une commande quand le cluster a déjà servi un
pic, en 161 et 89 ms juste après son démarrage ([mesures des 27 et 28/12/2026](../../docs/recherches/kubernetes-autoscaling.md#le-temps-de-réponse-pendant-que-les-copies-arrivent)).

**Les visites et commandes pas parties**, faute de visiteur libre, s'affichent sans mettre l'essai au rouge. Au-dessus de zéro,
la charge a été un peu plus faible que prévu.

Les preuves sont dans `tests/performance/results/`. Ce dossier n'entre pas dans Git, et chaque essai le remplace : copier
ailleurs ce qui doit être gardé.

| Fichier | Contenu |
|---|---|
| `report.html` | Les courbes, à ouvrir dans un navigateur |
| `copies.txt` | Une ligne toutes les 3 secondes environ : l'heure (UTC), les copies prêtes de Catalog, celles de la gateway |
| `summary.json` | Toutes les mesures de k6, et l'heure où la charge est partie (`loadStartedAt`). Le pic commence 40 secondes après |

## Si l'essai s'arrête

| Message | À faire |
|---|---|
| « … n'est pas installé dans le cluster » | Installer GoodFood : `bash infra/minikube/deploy-goodfood.sh`. |
| « La charge n'accepte que « mock » » | Les e-mails ou les paiements passent par un vrai fournisseur, et chaque commande l'appellerait. Relancer `deploy-goodfood.sh` sans option pour revenir au simulateur. |
| « notification-service n'a aucun pod prêt » | Attendre qu'il démarre. Sans lui, les messages attendraient dans RabbitMQ, et partiraient à son retour. |
| « catalog-service a déjà … copies prêtes » | L'essai précédent vient de finir, ou une charge tourne encore. Attendre qu'il n'en reste qu'une, visible avec `kubectl get hpa -n <namespace>`. |
| « Un conteneur tient déjà le port 5665 » | Un autre essai tourne : attendre sa fin, ou arrêter son conteneur (`docker ps` donne son nom). |
| « address already in use » | Un programme, hors de Docker, occupe le port 5665 : le fermer. |
| « Mise en route, essai … » | Rien : le script recommence tout seul, cinq fois au plus. |
| « TROP LENT » | Fermer ce qui occupe le PC, puis rejouer l'essai. S'il est encore trop lent, chercher ce qui a changé dans le service nommé, sa base ou la gateway. |
| « pas de réponse (erreur … de k6) » | Chercher ce numéro dans [la liste de k6](https://grafana.com/docs/k6/v2.4.x/javascript-api/error-codes/). |

## Limites

- **Le contrôle des simulateurs ne regarde que le cluster, et seulement au départ.** Un service lancé à la main sur le PC, et
  branché sur le RabbitMQ du cluster, n'est pas vu : l'arrêter avant l'essai s'il envoie de vrais e-mails.
- **Les paiements ne sont pas contrôlés** : c'est la Saga qui les demandera (DL-52 du livret, GF-112).
- **k6 partage le PC avec le cluster.** Il est limité à un processeur ; un PC déjà occupé fausse les temps de réponse.
- **Le test se joue sous Linux seulement**, comme la machine où l'on déploierait (choix du 27/12/2026). Pour essayer GoodFood sous
  Windows, il n'est pas nécessaire : [`infra/minikube/`](../../infra/minikube/README.md) suffit.
- **Rien ne suit la version de k6**, écrite en haut du lanceur (`K6_IMAGE`) : la monter à la main.
