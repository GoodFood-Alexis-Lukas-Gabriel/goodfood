# Kubernetes : ajouter des copies quand le processeur monte

Ce qui a été retenu est la décision D-50 du [livret](../livret-scrum.md), et ses limites sont en DL-50.

## Question

26/12/2026, pour GF-68 : au pic de midi, Kubernetes doit ajouter seul des copies du service chargé, puis revenir à une
seule. Que faut-il régler pour que ces copies arrivent à temps, et surtout pour qu'elles reçoivent des requêtes ? Quelles
autres mesures que le processeur pourraient les déclencher ?

## Réponse

Un HPA (*HorizontalPodAutoscaler*) compare le processeur utilisé à ce que le pod **demande** (`requests`), pas à sa limite.
Il ne fait qu'ajouter des pods : sans les réglages ci-dessous, une copie de plus ne reçoit rien, ou fait refuser des
requêtes.

### Six pièges

| Piège | Ce qui se passe | Réglage |
|---|---|---|
| `kubectl port-forward` | Il choisit un seul pod : la 2e gateway ne reçoit rien | `minikube tunnel`, qui passe par le Service |
| Les connexions gardées par la gateway | Kubernetes choisit une copie à l'ouverture d'une connexion, pas à chaque requête. Spring Cloud Gateway ne ferme jamais les siennes par défaut : une nouvelle copie de Catalog attend | `max-life-time: 30s` dans la gateway |
| Les connexions à PostgreSQL | Npgsql en ouvre jusqu'à 100 par pod, et la base en accepte 100 en tout | `Maximum Pool Size=10` pour Catalog |
| Les sondes | Sans réglage, Kubernetes attend 1 s. Celle de Catalog ouvre une connexion à la base : sous charge, trois réponses lentes écartent le seul pod | `timeoutSeconds: 5` |
| L'arrêt d'une copie | Kubernetes la retire du Service en même temps qu'il l'arrête : les requêtes envoyées à cet instant sont refusées | Une pause de 5 s avant l'arrêt (`preStop`), le conseil de Kubernetes et de Spring Boot. Elle est dans le chart de chaque service que la gateway appelle, sauf Keycloak : il s'arrête avant que son remplaçant démarre (`Recreate`), et une pause n'y changerait rien |
| L'outil de charge | Il garde lui aussi ses connexions | En rouvrir sans cesse : une par requête avec `curl` (`Connection: close`), une par visite de dix lectures avec k6 (`noVUConnectionReuse: true`, GF-80) |

### Le seuil de 80 %

- **Par défaut, la copie part à 88 %** : Kubernetes tolère 10 % d'écart. `behavior.scaleUp.tolerance: 0` retire cet écart à
  la montée (réglage stable en Kubernetes 1.37). Les autres réglages de montée gardent leur valeur par défaut.
- **Contrepartie** : une charge collée au seuil fait aller et venir la copie toutes les 3 à 6 minutes (simulation avec 500m
  demandés et une mesure par minute). Avec les 200m que Catalog demande depuis son cache, la 2e copie arrive dès 162m et s'en
  va sous 164m au total ; la 3e arrive dès 324m (calculé).
- **Le nombre de copies n'est plus écrit dans le Deployment** : sinon, Helm et le HPA se le disputeraient. Helm 4 n'écrase
  pas un champ réglé par un autre : il arrête la mise à jour. Vu le 26/12/2026 avec un Service changé à la main :
  « conflict with "kubectl-patch" using v1: .spec.type ».
- **Helm attend le HPA** (`DÉDUIT`) : Kubernetes 1.37 lui donne un `status.observedGeneration`, et `helm --wait` attend que
  Kubernetes ait lu la nouvelle version. C'est court : l'installation entière finit en 36 s. Il n'attend pas le tunnel :
  pour un Service `LoadBalancer`, il ne regarde pas l'adresse externe.

### Combien de copies

**Le processeur donne le maximum.** Le cluster a 4 CPU. À leurs limites, 3 Catalog (1 500m), 2 gateways (4 000m) et la base
de Catalog (500m) en demanderaient 6 000m. Une gateway ne dépasse 1 000m qu'à son arrivée, pendant 10 à 25 secondes ; ensuite,
320 à 380m lui suffisent au pic. Une copie de plus partagerait le même processeur : on montre le mécanisme, pas une puissance
sans limite.

| CPU demandé, tous services, Redis compris (calculé) | |
|---|---|
| Au repos | 2 575m |
| Copies au maximum | 3 475m |
| Avec Saga et Delivery | 3 875m |

Catalog y compte pour 200m par copie, au lieu de 500m avant son cache. Prometheus et Grafana (GF-78) ajoutent 200m.

**La mémoire suit**, en Mio :

| Calculé, sauf la première ligne | Mio |
|---|---|
| Tout le nœud, mesuré dans la CD du 26/12/2026 (run 51940409926) | 2 240 |
| 3 Catalog, 2 gateways et la base de Catalog portés à leurs limites, moins leur repos | 1 740 |
| **Au pic, avant Redis** | **3 980** |
| Redis, le cache de Catalog (GF-105), à sa limite | 128 |
| Saga, Delivery et leurs bases, à leurs limites | 1 280 |
| **Au pic, avec tous les services** | **5 388** |
| Reste sur le cluster par défaut (6 144) | 756 |

Prometheus et Grafana (GF-78) dépassent de 76 Mio ces 756 Mio si chacun monte à sa limite (832), mais ils n'en prennent
que 334 au plus, mesurés pendant le pic du 27/12/2026, tableau ouvert. Ce jour-là, tout le nœud monte à 3 749 Mio, contre
3 343 au même pic, joué sans eux une demi-heure plus tôt ([détail](prometheus-grafana-minikube.md)).

**Mesuré au pic** (essai 8 plus bas, sans Saga, Delivery ni Redis) : 3 323m de processeur et 2 769 Mio de mémoire sur tout
le nœud, pour environ 2 270 Mio au repos. Le calcul, 3 980 Mio, met chaque pod à sa limite : il reste donc de la marge. Avec
Redis à sa limite, ce pic monterait à 2 897 Mio, et il en resterait 3 247 sur 6 144 (calculé). **La base de Catalog, elle, est
au bout : 493m sur 500m.** Des copies de plus n'y changeraient rien, elles lisent toutes la même base.

**Pendant le test de charge** du 26/12/2026 (GF-80), une seule gateway et un seul Catalog au départ : 3 015m et 2 890 Mio au plus
sur tout le nœud, 420m pour la base de Catalog. Depuis que la limite de la gateway est à 2000m (27 et 28/12, supervision
allumée) : 2 924 et 3 431m, 3 686 Mio au plus. Quand une gateway neuve arrive en plein pic, 3 911m : le cluster est au bout.

**Les durées** dépendent du temps entre deux mesures de `metrics-server` : 60 s dans l'addon de minikube, 15 s depuis GF-80. Le
tableau compte les copies prêtes, relevées toutes les 3 secondes environ dans la colonne de droite.

| Mesuré le 26/12/2026 | Toutes les 60 s (essai 8) | Toutes les 15 s (test de charge) |
|---|---|---|
| 2e gateway, après le début de la pleine charge | 1 min | 10 s (de -3 à 30 s dans les essais suivants) |
| 3e Catalog, après le même moment | 2 min | 37 s (de 31 à 78 s) |
| Retour à une copie de chaque, après la fin de la charge | 3 min 45 s | 2 min 20 s |

Les deux charges montent autrement, par paliers à gauche, en 40 s à droite : une partie de l'écart vient de là.

15 s est le minimum conseillé par Metrics Server. minikube remet ses 60 s à chaque `minikube start` : `start-cluster.sh`
écrit donc les 15 s à chaque démarrage (`GOODFOOD_METRICS_RESOLUTION`, dans `cluster-settings.sh`).

Le calme de 120 s avant de retirer une copie, choisi pour couvrir deux mesures à 60 s, est gardé : pendant le test de charge,
chaque service est monté puis redescendu une seule fois. Plus court, une charge collée au seuil ferait aller et venir les copies
encore plus souvent (`DÉDUIT`).

### Le temps de réponse pendant que les copies arrivent

Environ 143 900 requêtes par essai et aucune en échec, mais des réponses plus lentes au début du pic. Le 28/12, la limite de
processeur de la gateway est passée de 1000m à 2000m (GF-113), et le cluster vient de démarrer :

| La carte, puis une commande | 26/12, limite de 1000m | 28/12, limite de 2000m |
|---|---|---|
| La moitié des réponses en moins de | 2 et 7 ms | 2 et 7 ms |
| 95 % en moins de | 181 et 56 ms | 161 et 89 ms |
| 99 % en moins de | 613 et 780 ms | 352 et 252 ms |
| La plus lente | 1,9 et 1,8 s | 0,7 et 0,7 s |

Sur un cluster qui a déjà servi un pic, avec 2000m : 95 % des réponses en 10 et 17 ms (27/12).

- **Tout le retard tient dans une vingtaine de secondes**, au début du pic. Le 26/12, 95 % des réponses y arrivaient en 777, puis
  606 ms ([courbes](../captures/autoscaling/k6-lunch-peak-curves.png)) ; à la fin du pic, en 2 ms.
- **Première cause : une gateway neuve** (mesurée le 27/12). Kubernetes lui donne aussitôt sa part des connexions, alors que Java
  compile encore son code. Avec 1000m, sa limite de processeur la freinait 97 % du temps : 137 à 542 ms par requête, contre 3 à
  6 ms pour la première gateway. Avec 2000m, elle rattrape son retard en une dizaine de secondes. Dans les 10 secondes les plus
  lentes après son arrivée, 95 % des réponses arrivent en :
  - 685 à 1 001 ms avec 1000m (sept arrivées) ;
  - 183, 192 et 279 ms avec 2000m (trois arrivées en plein pic).
- **Seconde cause : un Catalog qui vient de démarrer.** Au début du pic, il est à sa limite (jusqu'à 497m sur 500m) et ralentit
  tout, même sans 2e gateway : 295, 506 et 948 ms au pire, dans trois des cinq pics joués juste après un démarrage du cluster.
  GF-113 n'y change rien. Avec le cache (GF-105 et GF-106), Catalog ne prend plus que 324m au même pic, et la réponse la plus
  longue est de 241 ms ([mesure du 28/12](load-testing-tools.md#avec-la-saga-et-le-cache-de-catalog-28122026)).
- **Essayé et écarté** : Java sans son second compilateur (`-XX:TieredStopAtLevel=1`). La gateway répond plus vite à son arrivée,
  mais prend ensuite 2,2 fois plus de processeur (731 à 811m au lieu de 317 à 375m).
- **Pas essayé** : faire passer quelques requêtes à la gateway avant qu'elle se dise prête, ou en garder deux aux heures de pointe.

**La limite du test de charge** est fixée à partir de ces mesures (D-52) : 95 % des réponses en une seconde au plus, la carte et
les commandes comptées à part. Au-delà d'une seconde, une personne perd le fil de ce qu'elle faisait (Nielsen Norman Group, plus
bas). La marge est large exprès : un essai presque pareil, le même soir, donnait 34 ms
([note](load-testing-tools.md#essais-26122026-clusters-jetables-de-4-cpu-et-6-144-mio-sous-linux)), et un PC déjà occupé fausse
les temps. Ce qu'elle laisse passer : une carte qui irait de 161 à 900 ms. Le temps s'affiche donc à chaque essai.

### Après le cache de Catalog : que doit-il demander ?

Mesuré le 28/12/2026 (GF-116), avec Redis et la Saga, sans Delivery. C'est la charge du pic de midi, où seul change le
nombre de visites par seconde. Une visite lit dix fois la carte. Aucune requête n'a échoué, et toutes les commandes de chaque
essai, 660 ou 661, sont payées une seule fois. La gateway passe toujours à deux copies, puis revient à une.

| Catalog demande, au plus | Visites par seconde | Copies de Catalog au plus | 95 % des réponses, carte puis commande | Nœud au plus, sur 4 000m |
|---|---|---|---|---|
| 500m, 500m | 100, deux passages | 1 | 1 et 10 à 11 ms | 2 224m |
| | 150 | 1 | 1 et 14 ms | 2 591m |
| | 200 | 1 | 1 et 15 ms | 2 742m |
| | 250 | 2 | 60 et 49 ms | 3 731m |
| | 300, trois passages | 3 | 107 à 225 et 23 à 193 ms | 3 857 à 3 976m |
| 250m, 500m | 100, six passages | 2 ou 3 | 1 à 2 et 12 à 25 ms | 2 713m |
| | 200 | 3 | 3 et 15 ms | 3 379m |
| | 300, trois passages | 3 | 215 à 427 et 244 à 2 044 ms, **un essai sur trois au rouge** | 4 011m |
| **200m, 500m** | 100, deux passages | 3 | 1 à 2 et 12 à 17 ms | 2 607m |
| | 200 | 3 | 2 et 16 ms | 3 822m |
| | 300, trois passages | 3 | 218 à 404 et 2 152 à 3 519 ms, **trois essais sur trois au rouge** | 4 005m |
| 250m, 250m | 100, deux passages | 2 | 2 à 31 et 22 à 53 ms | 2 537m |
| | 200 | 3 | **872 et 1 151 ms, essai au rouge** | 2 963m |

- **200m demandés, et 500m au plus, sont retenus** : la copie part à 160m. Au pic, Catalog est prêt à deux copies en 23 à 31 s,
  à trois en 69 à 89 s, et chaque copie peut encore monter à 500m.
- **250m est écarté, la marge est trop mince** : son seuil, 200m, tombe au milieu de ce que prend un seul Catalog au pic une fois
  chaud (176 à 221m). Au second de deux pics de suite, il lisait 171, puis 198m, juste avant l'arrivée de la copie. Et au
  sixième passage, elle n'est arrivée qu'après 48 s, au lieu de 18 à 35 : elle pourrait ne pas venir.
- **À 100 visites par seconde, cette copie est une avance, pas un besoin** : une seule répond aussi vite. Elle devient utile vers
  250 visites par seconde, quand la première arrive au bout de ses 500m.
- **Baisser aussi la limite est écarté** : à 200 visites par seconde, trois copies à 250m répondent bien moins vite qu'une seule à
  500m.
- **Ce que ce choix coûte : au triple du pic prévu, l'essai finit au rouge**, alors qu'il passe avec 500m demandés. Sa limite :
  95 % des réponses en une seconde au plus. À 300 visites par seconde, le nœud donne tout son processeur : les commandes
  attendent, mais aucune n'est perdue. Dans les essais au rouge, les deux Catalog neufs et la 2e gateway démarrent à quelques
  secondes d'écart et se disputent ce processeur (`DÉDUIT` des relevés). Tenir ce débit demanderait une machine plus grande.
- **Sans Redis, rien ne change** : 259m et une copie, à 100 visites par seconde. Chaque copie garde la carte 5 secondes dans sa
  propre mémoire (D-54).

Le premier des deux pics à 100 visites par seconde avec 200m, en images : la sortie de
[`kubectl`](../captures/autoscaling/kubectl-hpa-and-pods-with-cache.txt) avant, pendant et après, et les
[courbes de k6](../captures/autoscaling/k6-lunch-peak-curves-with-cache.png).

### Autres mesures que le processeur

| Mesure | Ce qu'il faut | Avis |
|---|---|---|
| Mémoire | Rien : Metrics Server la donne déjà | Non. La gateway prend au repos 187 à 207 Mio sur les 256 demandés, soit 73 à 81 % : la copie partirait sans charge. Et Java comme .NET rendent peu leur mémoire (`DÉDUIT`) |
| Requêtes par seconde, temps de réponse | Prometheus, puis `prometheus-adapter` ou KEDA | Les afficher d'abord dans Grafana (GF-77 à GF-79). S'en servir pour ajouter des copies serait un autre ticket |
| Messages en attente dans RabbitMQ | KEDA, sans Prometheus | Utile à Order ou à Payment, pas à Catalog ni à la gateway |
| Heure fixe, avant midi et avant le soir | KEDA, ou un CronJob qui change le minimum | Piste, pas décidée |

### Répartir le processeur selon l'usage réel

Question de Gabriel, le 29/12/2026 : adapter la puissance de chaque service à la machine et à ce qu'il consomme, plutôt
que d'écrire un nombre fixe. 1000m valent un cœur, sur toutes les machines : 500m donnent à peu près la même puissance sur
un PC à 4 ou à 48 cœurs. Notre cluster a 4 cœurs partout, même sur un PC qui en a 20.

**Deux choses s'adaptent déjà.** Le processeur qu'un service n'utilise pas sert aux autres, jusqu'à leur limite ; s'il n'en
reste plus, celui qui demande le plus en reçoit le plus. Et le HPA ajoute des copies à Catalog et à la gateway. Seule la
demande de chaque service est un nombre écrit à la main, qu'on règle d'après les mesures. Sur les douze pics à 100 visites
par seconde du 28/12/2026, tous réglages de Catalog confondus :

| Service | Au plus fort de chaque pic, copies comprises | Demande, par copie |
|---|---|---|
| Gateway | 1 144 à 2 054m, surtout quand une copie démarre | 500m |
| Catalog | 259 à 602m | 200m |
| Order | 18 à 157m | 100m |
| Payment, Saga, Notification, Keycloak | 112m au plus chacun | 100m chacun |

**Pour aller plus loin** (rien n'est essayé, GF-117) :

| Piste | Ce qu'elle apporte | Ce qui l'arrête |
|---|---|---|
| Demander un pourcentage de la machine | La demande suit la taille du PC | À 10 % de 20 cœurs, Catalog aurait 2000m, et sa copie partirait à 1600m : il n'y arrive jamais, donc le pic ne montrerait plus rien. Kubernetes n'accepte que des quantités fixes : le script ferait le calcul |
| Donner plus de cœurs au cluster sur un PC puissant | Le triple du pic passerait sans doute (`DÉDUIT` : c'est le processeur du nœud qui manque) | Le réglage existe (`GOODFOOD_MINIKUBE_CPUS`), mais la démonstration changerait d'un PC à l'autre |
| Vertical Pod Autoscaler : il ajuste la demande d'après l'usage passé | Il peut changer un pod sans le redémarrer, ou seulement donner un conseil (mode `Off`) | Sa doc déconseille de s'en servir sur le processeur d'un service qui a déjà un HPA : possible pour Order, Payment ou la Saga, pas pour Catalog ni la gateway |
| Ouvrir des copies avant midi et avant le soir | Les copies sont prêtes avant la foule | L'usage passé prévoit mal un pic qui revient à heure fixe : il faut écrire l'horaire |

Quand les 4 cœurs sont tous pris, donner plus à un service, c'est prendre aux autres : il faut alors une machine de plus.

### Essais faits sans cluster (26/12/2026)

**Limite de connexions.** Catalog et PostgreSQL en conteneurs, 0,5 CPU et 256 Mio chacun ; 4 000 appels à `/health/ready`,
100 à la fois ; cinq passages.

| | Avec la limite de 10 | Sans limite |
|---|---|---|
| Connexions ouvertes au plus | 10 | 92 à 99 |
| Réponses `503` | 0 | 2, 6 et 15, dans trois passages sur cinq |
| Réponse la plus lente | 199 à 285 ms | 356 à 1 195 ms |
| Réponse médiane | 90 à 98 ms | 90 à 110 ms |

- **Un seul Catalog suffit donc à remplir la base**, qui refuse alors les suivants (« sorry, too many clients already »).
  Notre compte `catalog` est superutilisateur de sa base : il prend aussi les 3 connexions que PostgreSQL réserve.
- Sans limite, la réponse la plus lente dépasse 1 s, le délai par défaut des sondes. Aucune ne dépasse 5 s. C'est une
  indication : seul l'essai de charge dans le cluster dira si 5 s suffisent.

**Connexions renouvelées.** La vraie gateway devant un petit serveur local, 75 s à environ 10 requêtes par seconde.

- Avec 30 s : une connexion neuve à 0, 30 et 60 s. Avec 1 h : une seule du début à la fin. Le réglage est donc bien lu.
- Un flux de 70 s n'est pas coupé, dans les deux cas : l'âge se vérifie quand la connexion est rendue ou reprise. Un suivi
  de livraison ouvert ne sera donc pas coupé par ce réglage.

### Essai du tunnel (26/12/2026, cluster jetable, sous Linux)

- **Il marche** : ouvert en IPv4 et IPv6, sans mot de passe, il sert les deux copies de la gateway et reste ouvert quand un
  pod est supprimé. 60 appels se sont partagés 35 et 25 entre les deux ; pendant la suppression, 150 appels sur 150 ont
  réussi. L'arrêt rend le port.
- **Port déjà pris** : minikube dit quand même « Tunnel successfully started », l'autre programme répond, et le tunnel ne
  s'ouvre pas une fois le port libéré : il faut le relancer. Si l'autre programme n'écoute que sur `127.0.0.1`, le tunnel
  s'ouvre seulement en IPv6.
- **`--bind-address localhost` est nécessaire** : l'option force le passage par SSH. Sans elle, sous Linux, minikube peut
  ajouter une route, demander `sudo` et ne pas ouvrir `localhost`.

### Essais dans le cluster (26/12/2026)

Clusters Minikube jetables sous Linux : 2 CPU et 3 072 Mio pour les essais 5 et 6, 4 CPU et 6 144 Mio pour les suivants. La
charge lit une seule adresse, la carte d'un restaurant, à travers le tunnel et la gateway. L'essai 11, le 27/12, fait
exception : il passe aussi des commandes, et joint le nœud sans tunnel.

| N° | Question | Résultat |
|---|---|---|
| 5 | La mise à jour garde-t-elle deux copies en marche, sans conflit entre Helm et le HPA, et sans tunnel ouvert ? | Oui : deux copies de chaque avant et après, aucun conflit. Sans tunnel, l'installation finit en 36 s |
| 6 | Une gateway et un Catalog arrivés pendant la charge reçoivent-ils des requêtes ? Avec 30 s, puis 1 h de `max-life-time` | Avec 30 s, oui : 935 et 924 requêtes pour les deux Catalog, 490 et 458 pour les deux gateways. Avec 1 h, la 2e copie de Catalog n'en reçoit **aucune** (1 859 et 0) : le réglage est nécessaire |
| 7 | Après `minikube stop` puis un nouveau démarrage, une copie de trop apparaît-elle ? | Non : une copie de chaque pendant 4 minutes, au repos comme après le redémarrage |
| 8 | Charge par paliers : Catalog passe-t-il de 1 à 3 copies puis à 1, la gateway de 1 à 2 puis à 1, avec des `200` seulement ? En combien de temps, avec quels processeur et mémoire ? | Oui, et 347 605 réponses `200` sur 347 605. La 2e copie de Catalog part quand le HPA lit 423m : sans la tolérance à 0, il aurait attendu 440m. À fond, environ 990 requêtes par seconde, 95 % en moins de 99 ms. Durées, processeur et mémoire : plus haut |
| 8 bis | Une copie arrêtée sous la charge fait-elle perdre des requêtes ? Six arrêts, à 200 requêtes par seconde | Sans pause, **oui** : 3 perdues sur 28 440. Avec la pause de 5 s, aucune sur 84 600, en deux passages |
| 9 | À 400m ou à 500m demandés, quand part la 2e copie, et quel est alors le temps de réponse ? | À 400m, dès le palier de 360m (346m lus par le HPA) : 95 % des réponses arrivent en moins de 9 ms, la copie n'est pas encore utile. À 500m, elle ne part pas à ce palier (337m), mais à 424m, quand ce temps monte à 105 ms : **500m est gardé**. C'était avant le cache : voir [plus haut](#après-le-cache-de-catalog--que-doit-il-demander-) |
| 10 | La CD reste-t-elle verte, avec une seule copie ? | Oui : [run du 26/12](https://github.com/GoodFood-Alexis-Lukas-Gabriel/goodfood/actions/runs/51987847021), les dix pods de GoodFood prêts, une copie de Catalog et une de la gateway, un maximum de 1 dans les deux HPA. Ils n'avaient pas encore lu le processeur quand la CD s'est arrêtée (52 s après leur création) |
| 11 | Remplacer Order trois fois pendant que des commandes arrivent fait-il perdre des requêtes ? Le 27/12, 40 doubles clics par seconde pendant une minute (GF-111) | Sans pause, **oui** : 94 requêtes en échec sur 6 222. Avec la pause de 5 s, aucune sur 6 222, et 2 401 commandes pour 2 401 doubles clics. Payment a la même pause, sans essai : seul Stripe l'appelle à travers la gateway |

- **Des réponses de 2 à 10 s viennent de l'outil de charge, pas de GoodFood** : voir plus bas.
- **Qui a reçu les requêtes ?** Pour la gateway, son journal, une ligne par requête. Catalog n'écrit pas les siennes : lire
  `http_server_request_duration_seconds_count` sur `/metrics` (port 8081) de chaque pod.
- **Obtenir deux copies sans charge** : passer le minimum à 2 (`autoscaling.minReplicas`). Le HPA annulerait un
  `kubectl scale`.
- **Ces charges sont mesurées sans cache.** Avec lui (GF-105 et GF-106), Catalog ne prend plus que 324m au pic de midi. Ce qu'il
  demande a donc été [mesuré à nouveau](#après-le-cache-de-catalog--que-doit-il-demander-).

### Les réponses de plusieurs secondes sous charge

Dans chaque essai à plus de 250 requêtes par seconde, quelques réponses mettent de 2 à 10 s. Relevé des mêmes requêtes en trois
endroits, 3 minutes à environ 300 requêtes par seconde :

| Vu par | Plus d'une seconde | La plus longue |
|---|---|---|
| Le client | 321 sur 63 592 | 3,1 s |
| La gateway | 0 | 59 ms |
| Catalog | 0 | moins de 1 s |

- **L'attente est avant la gateway**, à l'ouverture de la connexion. Sa file d'attente n'a jamais été pleine (`ListenDrops` :
  0), mais son noyau a écarté 4 573 connexions dont le port venait de servir (`PAWSTimewait`). Le cluster a renvoyé
  exactement autant de demandes (`TCPSynRetrans` : 4 573) : presque toutes aboutissent aussitôt, 321 ont attendu.
- **Cause** (`DÉDUIT`) : l'outil ouvre une connexion par requête, et le tunnel les fait toutes partir de la même adresse. Ses
  28 000 ports ne suffisent plus quand chacun reste réservé une minute.
- **Évité dans le test de charge** (GF-80) : k6 lit dix fois la carte par connexion et joint le nœud sans le tunnel. Dans un
  essai jetable du 26/12/2026, 140 558 requêtes, l'ouverture d'une connexion n'a jamais pris plus de 10 ms, et la réponse
  la plus longue a mis 1,6 s.

## Sources

Lues le 26/12/2026, dans la version que le POC utilise quand elle est écrite ici.

- Kubernetes 1.37 : [HPA](https://kubernetes.io/docs/concepts/workloads/autoscaling/horizontal-pod-autoscale/) (calcul,
  tolérance, retrait de `replicas` du Deployment) ;
  [`kube_features.go`](https://github.com/kubernetes/kubernetes/blob/v1.37.0/pkg/features/kube_features.go)
  (`HPAConfigurableTolerance` stable, `HPAGeneration` en bêta) ;
  [`replica_calculator.go`](https://github.com/kubernetes/kubernetes/blob/v1.37.0/pkg/controller/podautoscaler/replica_calculator.go) ;
  [sondes](https://kubernetes.io/docs/tasks/configure-pod-container/configure-liveness-readiness-startup-probes/) (1 s par
  défaut) ; [arrêt d'un pod](https://kubernetes.io/docs/concepts/workloads/pods/pod-termination/) (la pause `preStop` passe avant le
  signal d'arrêt, dans les 30 s laissées par défaut). `kubectl get … --watch` n'accepte qu'un type de ressource à la fois
  ([`get.go`](https://github.com/kubernetes/kubernetes/blob/v1.37.0/staging/src/k8s.io/kubectl/pkg/cmd/get/get.go)).
- minikube 1.39.0 : [`tunnel.go`](https://github.com/kubernetes/minikube/blob/v1.39.0/cmd/minikube/cmd/tunnel.go)
  (`--bind-address` force SSH) et
  [`ssh_conn.go`](https://github.com/kubernetes/minikube/blob/v1.39.0/pkg/minikube/tunnel/kic/ssh_conn.go) (une liaison vers
  l'adresse du Service). `man ssh_config` pour `localhost` en IPv4 et IPv6.
- Metrics Server : [FAQ](https://github.com/kubernetes-sigs/metrics-server/blob/master/FAQ.md) (15 s au minimum).
- Helm 4.3.3, qui lit l'état des ressources avec
  [`cli-utils` 1.2.2](https://github.com/fluxcd/cli-utils/blob/v1.2.2/pkg/kstatus/status/core.go). Conflit sur un champ :
  [`client.go`](https://github.com/helm/helm/blob/v4.3.3/pkg/kube/client.go) (`patchResourceServerSide`, avec
  `--force-conflicts` à `false` par défaut).
- Spring Cloud Gateway 5.1.1 :
  [`HttpClientProperties.java`](https://github.com/spring-cloud/spring-cloud-gateway/blob/v5.1.1/spring-cloud-gateway-server-webflux/src/main/java/org/springframework/cloud/gateway/config/HttpClientProperties.java)
  (`maxLifeTime` vide par défaut).
- Spring Boot : [arrêt dans Kubernetes](https://docs.spring.io/spring-boot/how-to/deployment/cloud.html) (« there is a window during
  which traffic can be routed to a pod that has also begun its shutdown processing »).
- [Npgsql](https://www.npgsql.org/doc/connection-string-parameters.html) (`Maximum Pool Size`, 100 par défaut) ;
  [PostgreSQL 17](https://www.postgresql.org/docs/17/runtime-config-connection.html) (100 connexions, dont 3 réservées aux
  superutilisateurs) ; [wiki de PostgreSQL](https://wiki.postgresql.org/wiki/Number_Of_Database_Connections) (environ 9
  connexions actives pour 4 CPU, pour toute la base : un ordre de grandeur).
- Autres mesures : [prometheus-adapter](https://github.com/kubernetes-sigs/prometheus-adapter), KEDA pour
  [RabbitMQ](https://keda.sh/docs/2.18/scalers/rabbitmq-queue/) et pour [une heure fixe](https://keda.sh/docs/2.18/scalers/cron/).
- Répartir le processeur, lues le 29/12/2026 : [unités, demande et limite](https://kubernetes.io/docs/concepts/configuration/manage-resources-containers/)
  (« always specified as an absolute amount of resource, never as a relative amount » ; « The CPU request typically defines a
  weighting ») ; [changer un pod sans le redémarrer](https://kubernetes.io/docs/tasks/configure-pod-container/resize-container-resources/),
  stable depuis Kubernetes 1.35 ; Vertical Pod Autoscaler :
  [limites connues](https://github.com/kubernetes/autoscaler/blob/master/vertical-pod-autoscaler/docs/known-limitations.md),
  [modes](https://github.com/kubernetes/autoscaler/blob/master/vertical-pod-autoscaler/docs/api.md) et
  [usages qui reviennent à heure fixe](https://github.com/kubernetes/autoscaler/blob/master/vertical-pod-autoscaler/enhancements/3919-customized-recommender-vpa/README.md).
- k6 : [options](https://grafana.com/docs/k6/latest/using-k6/k6-options/reference/) (`noVUConnectionReuse`).

- Temps de réponse : [Nielsen Norman Group](https://www.nngroup.com/articles/response-times-3-important-limits/) (« 1.0 second is
  about the limit for the user's flow of thought to stay uninterrupted »).

## Limites

- **Les essais numérotés de cette note, sauf le 11, ne lisent qu'une adresse**, sans commande. Le
  [test de charge](../../tests/performance/README.md) (GF-80) y ajoute des commandes. Avant GF-116, aucune n'était payée pendant
  les mesures : la Saga, qui demande les paiements, n'était pas encore installée.
- **La gateway part à 20 % de sa limite, pas à 80** : lui demander 2000m porterait le total à 6 475m, pour 4 CPU.
- **Un PC à 4 CPU logiques** laisserait une copie en attente (`Pending`) avec Delivery, Prometheus et Grafana ensemble : il
  manquerait 75m (calculé). Le Job de migration de Catalog demande lui aussi 200m : une mise à jour lancée quand les copies
  sont au maximum pourrait échouer après 5 minutes (`DÉDUIT`).
- **À la descente**, un suivi de livraison ouvert est coupé si le pod de la gateway qui le porte s'arrête : le client doit se
  reconnecter (`DÉDUIT`).
- **Revenir en arrière** : le faire quand il n'y a qu'une copie. Avec plusieurs, l'ancien chart demanderait une copie, et
  Helm s'arrêterait sur le conflit (`DÉDUIT`).
- Le tunnel n'est essayé que sous Linux ; Windows, avec Git Bash, et macOS restent à essayer.

## Pourra resservir pour

GF-77 à GF-79 (supervision), GF-85 (répétition générale), GF-105 et GF-106 (Redis), GF-117 (répartir le
processeur). Un HPA sur Order n'est pas utile aujourd'hui : au pic, il prend 125m de processeur sur les 500m qu'il peut
utiliser.
