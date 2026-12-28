# Prometheus et Grafana dans notre Minikube

## Question

Comment voir ce que fait GoodFood (requêtes, erreurs, temps de réponse, copies, commandes, paiements) et être prévenu d'un incident, dans un cluster de 6 144 Mio, avec Prometheus et Grafana, que demande le [cadrage](../cadrage-poc.md) ? Recherche et essais des 27 et 28/12/2026, pour GF-77, GF-78 et GF-79. Le choix est dans le [livret](../livret-scrum.md) (D-53), le mode d'emploi dans [`infra/monitoring/`](../../infra/monitoring/README.md).

## Réponse

### Les façons de l'installer

| Façon | Ce qu'elle apporte | Ce qu'elle laisse |
|---|---|---|
| **Un petit chart à nous**, deux pods (retenu) | Rien d'inutile, le même style que nos autres charts, lisible en entier à la soutenance | Tout est à écrire, tableau et alertes compris |
| `kube-prometheus-stack`, le chart le plus connu | Tout prêt, tableaux de Kubernetes compris | Un opérateur, des droits sur tout le cluster, plusieurs pods de plus. Autour de 700 Mio au repos dans [une mesure publiée](https://turingpi.com/monitor-turing-pi-cluster-prometheus-grafana-arm64/) sur trois nœuds |
| `grafana/otel-lgtm`, une seule image | Une commande | 914 Mio à télécharger, avec trois outils dont on ne se sert pas |
| VictoriaMetrics à la place de Prometheus | Moins de mémoire, d'après son éditeur | Le cadrage nomme Prometheus |
| Un addon de Minikube | — | Il n'y en a pas dans minikube 1.39.0 |

Prometheus lit chaque pod qui porte les annotations `prometheus.io/*`, déjà dans nos charts. Il lui faut deux droits : lister les pods de `goodfood` (un `Role`), et lire les mesures du nœud, pour le processeur et la mémoire de chaque pod (`nodes/metrics`, un `ClusterRole` : un nœud n'appartient à aucun namespace). `nodes/proxy`, souvent donné en exemple, permet aussi d'agir sur les pods : à éviter.

### La mémoire : le cluster par défaut suffit

Le même [pic de midi](../../tests/performance/README.md), joué deux fois le 27/12 sur 4 processeurs et 6 144 Mio, sans la Saga ni Delivery (gateway limitée à 1000m, avant GF-113). La seconde fois, avec la supervision et son tableau ouvert dans un navigateur :

| Mesure | Sans supervision | Avec |
|---|---|---|
| Mémoire du nœud au plus haut | 3 343 Mio | 3 749 Mio |
| Requêtes, dont en échec | 143 891, 0 | 143 891, 0 |
| Carte, 95 % des réponses | en 367 ms au plus | en 204 ms au plus |
| Commandes, 95 % des réponses | en 50 ms au plus | en 28 ms au plus |
| Réponse la plus longue, carte puis commandes | 1 953 et 1 319 ms | 2 360 et 2 291 ms |
| Troisième copie de Catalog | à 46 s | à 70 s |
| Deuxième copie de la gateway | à 18 s | à 27 s |

Prometheus est monté à 58 Mio (limite 320), Grafana à 276 (limite 512) ; à un autre pic, à 70 et 307. Avec la Saga, Delivery et leurs bases, 1 280 Mio de plus à leurs limites, on arriverait à 5 029. Les temps de réponse et l'arrivée des copies varient d'un essai à l'autre : rejoué une fois de plus avec la supervision, le même pic a ses réponses les plus longues à 1 309 et 952 ms, donc plus courtes que sans elle, et sa troisième copie de Catalog à 78 s. Ces trois essais ne disent pas si la supervision ralentit GoodFood. Avec elle, le pic reste sous sa limite, une seconde pour 95 % des réponses.

### Grafana 13.4.1 plutôt que 13.4.0

Nos images attendent d'habitude 14 jours après leur sortie. Grafana 13.4.1 n'en a que 5 : la version d'avant a une [faille critique](https://grafana.com/security/security-advisories/cve-2026-142621/), que peut utiliser un simple lecteur. La 13.4.1 la corrige, avec six autres. Elle aura 14 jours le 05/01/2027.

### Ce que chaque service publie

- **.NET** (Catalog, Order) : requêtes, durées et erreurs, avec leurs histogrammes, sans rien régler.
- **Gateway** : elle publie déjà ses requêtes par route (`spring_cloud_gateway_requests_seconds`), alors que sa documentation dit ces mesures coupées par défaut. Il a fallu un seul réglage (GF-77), les tranches de durée : sans elles, le temps de réponse de 95 % des requêtes ne se calcule pas sur plusieurs copies.
- **Payment** et **Delivery** : aucune mesure de leurs requêtes HTTP. Celles qui passent par la gateway se voient chez elle.
- **Dans un test Spring Boot 4**, le module `spring-boot-micrometer-metrics-test` coupe les mesures : dès qu'il est là, `/actuator/prometheus` répond 404 sans `@AutoConfigureMetrics`. Sans lui, l'adresse répond comme en vrai : GF-77 ne l'a pas ajouté.
- **RabbitMQ** : `/metrics` ne donne que des totaux. Le nombre de messages par file, celles des messages mis de côté comprises, est dans `/metrics/detailed?family=queue_coarse_metrics`.

### Trois pièges, tous vus en essayant

1. **Un tableau qui ne se rafraîchit pas.** Grafana 13.4.1 n'accepte que les délais de sa liste (5 s, 10 s, 30 s, 1 min…). Il ignore « 15s » sans le dire : la page restait à 1 989 commandes quand Prometheus en comptait 2 651. Il faut ajouter « 15s » à `timepicker.refresh_intervals`. `check-files.sh` le contrôle.
2. **La première erreur ne compte pas.** Un compteur n'existe qu'à partir de son premier événement, et `rate()` comme `increase()` mesurent une hausse entre deux valeurs : trois erreurs 500 d'un coup ne donnaient rien à l'écran. On donne donc la valeur 0 à ce qui n'a encore rien compté (`… or … * 0`, dans une sous-requête). Les mêmes erreurs se voient alors en 9 secondes.
3. **Ce qu'un pod compte juste avant de s'arrêter est perdu.** Prometheus passe toutes les 15 secondes. Cinq paiements refusés pendant un redémarrage de Payment : l'ancien pod en a traité trois, jamais lus, et l'alerte n'est pas partie. Aucune requête ne le rattrape.

### Les alertes, provoquées dans un cluster d'essai

| Panne provoquée | Ce que montre le tableau |
|---|---|
| Un message illisible envoyé à Order | « Messages mis de côté » passe à ALERTE en 17 s, et le panneau du bas nomme la file. OK 15 s après l'avoir vidée |
| Cinq paiements refusés d'affilée | « Paiements en échec » passe à ALERTE en 36 s. Un seul refus ne l'allume pas |
| L'annotation de Catalog retirée | `install-monitoring.sh` s'arrête en nommant Catalog ; « Service perdu » passe à ALERTE, puis à OK une fois l'annotation remise |

Et la supervision elle-même : avec une image de Grafana qui n'existe pas, son installation échoue au bout de 5 minutes en montrant la cause, pendant que GoodFood répond (307 demandes sur 307) et qu'Order se redéploie. Après un arrêt du cluster, tout revient en 59 s, anciennes mesures comprises.

Le 28/12, avec la Saga et Redis, le tableau est resté ouvert une heure, un pic de midi au début : 3 840 demandes de mesures, aucun panneau en erreur. Grafana prend 304 Mio au plus (limite 512) et Prometheus 105 (limite 320), stables une fois le pic passé ; le nœud, 3 732 Mio au plus. « Commandes à reprendre à la main » est passée à ALERTE pendant le pic, avec de vraies mesures de la Saga, puis à OK toute seule, un quart d'heure après le dernier cas.

Des règles écrites pour Prometheus plutôt que dans Grafana : `promtool` rejoue leurs cas d'essai sans cluster, à chaque PR.

## Sources

Lues le 27/12/2026.

- Prometheus 3.17.0 : [découverte des pods](https://github.com/prometheus/prometheus/blob/v3.17.0/docs/configuration/configuration.md), [conservation des mesures](https://github.com/prometheus/prometheus/blob/v3.17.0/docs/storage.md), [essais de règles](https://prometheus.io/docs/prometheus/latest/configuration/unit_testing_rules/).
- Grafana 13.4.1 : [fichiers lus au démarrage](https://github.com/grafana/grafana/blob/v13.4.0/docs/sources/administration/provisioning/index.md), [mémoire conseillée](https://github.com/grafana/grafana/tree/v13.4.0/docs/sources/setup-grafana/installation), [avis de sécurité](https://grafana.com/security/security-advisories/). La liste des délais est `defaultIntervals`, dans `packages/grafana-ui/src/components/RefreshPicker/RefreshPicker.tsx`.
- Kubernetes : [droits sur les mesures d'un nœud](https://kubernetes.io/docs/reference/access-authn-authz/kubelet-authn-authz/).
- RabbitMQ 4.4.2 : [mesures par file](https://github.com/rabbitmq/rabbitmq-server/blob/v4.4.2/deps/rabbitmq_prometheus/README.md).
- [grafana/otel-lgtm](https://github.com/grafana/docker-otel-lgtm), [VictoriaMetrics](https://docs.victoriametrics.com/).

## Limites

- Essayé sur un seul PC, sous Linux, sans Delivery : ses mesures ne sont essayées qu'avec des valeurs inventées.
- Le tableau n'est pas resté ouvert plus d'une heure (28/12). Prometheus garde en mémoire ses mesures les plus récentes, environ deux heures, avant de les ranger sur le disque : il peut monter encore un peu (`DÉDUIT` de sa documentation).
- Les bases n'ont pas de mesures à elles : on ne voit que leur processeur et leur mémoire.
- Les versions et les failles sont celles du 27/12/2026.

## Pourra resservir pour

- GF-80 et GF-81 : montrer le pic de midi et une panne sur le tableau.
- GF-84 : les captures du dossier de soutenance.
- La Saga et Delivery, quand leurs charts arriveront : garder leurs annotations `prometheus.io/*`.
