# Redis : le cache de Catalog dans Minikube

Ce qui a été retenu est la décision D-51 du [livret](../livret-scrum.md), et ses limites sont en DL-51.

## Question

26/12/2026, pour GF-105 : comment installer un Redis d'un seul pod qui sert seulement de cache à Catalog (.NET 10) ? Et
comment Catalog doit-il s'y connecter pour répondre quand même si Redis manque, dans les 5 secondes qu'Order lui laisse ?
Le code du cache est celui de GF-106, décrit dans le [README de Catalog](../../services/catalog-service/README.md#cache).

## Réponse

- **Redis se règle en trois points** : rien sur le disque, une limite de mémoire sous celle du pod, et l'effacement de ce
  qui a servi il y a le plus longtemps.
- **Catalog a son propre compte**, qui ne peut rien administrer. Le compte par défaut, qui a tous les droits, est coupé.
- **Les délais par défaut du client .NET sont trop longs** : Redis absent, la première lecture attend 7 à 15 secondes
  (mesuré). Avec les délais courts de l'adresse, elle attend 0,5 seconde.
- **`HybridCache` avale les erreurs de lecture et d'écriture**, pas celles d'un effacement.

### L'image

- **`redis:8.12.2`**, la variante Debian : la dernière version au 26/12/2026, une correction de sécurité. 59 Mo à télécharger.
- **Licence** : depuis Redis 8, au choix RSALv2, SSPLv1 ou AGPLv3. Lancer l'image officielle sans la modifier, comme nous, ne
  demande rien de plus (`DÉDUIT` de la page des licences ; ce n'est pas un avis juridique).
- **Valkey 9.2.2** est l'autre choix connu : licence BSD, image deux fois plus petite. Pas essayé avec le client .NET.
- **L'image charge des modules** (recherche, JSON, séries de temps) par son script de démarrage. Lancer `redis-server`
  directement évite ce script, donc ces modules.
- **Son compte et son groupe sont 999.** Dans la variante Alpine (`redis:8.12.2-alpine`), le groupe est 1000.

**Trivy trouve trois failles dans l'image Alpine** (26/12/2026, et encore le 28, avec la règle de la CI : HIGH et CRITICAL qui ont un
correctif). Elles sont toutes dans BusyBox 1.37.0-r30, les petites commandes du système : CVE-2026-124747 (`wget`),
CVE-2026-140044 (serveur HTTP) et CVE-2026-38754 (shell). Le pod ne lance que `redis-server`, donc aucune des trois ne sert
quand il tourne (`DÉDUIT`) ; seule la commande qui [mesure le cache](../../infra/data/README.md#mesurer-le-cache), lancée à la
main, passe par le shell. Alpine a publié les correctifs, mais l'image n'a pas été reconstruite depuis le 11/12/2026.

| | `redis:8.12.2-alpine` | `redis:8.12.2` (Debian) |
|---|---|---|
| CRITICAL | 0 | 0 |
| HIGH avec un correctif | 3 failles, dans 3 paquets : 9 constats | 0 |
| HIGH sans correctif | 0 | 16 failles : 52 constats |
| À télécharger | 45 Mo | 59 Mo |
| Les essais 1, 2, 4 et 5 | passent, sauf ce contrôle de l'image | passent tous, avec le groupe 999 |

- **La CI ne voit pas ces failles** : elle ne contrôle que les images que nous construisons (DL-54). Dependabot, lui, propose
  les nouvelles versions de cette image (GF-110).
- **Le chart prend la variante Debian**, depuis le 28/12/2026 : l'image Alpine n'était toujours pas reconstruite. Ce qu'on y
  perd : 14 Mo de plus à télécharger, et des failles que personne ne peut encore corriger.

### Le réglage

- **`save ""`** : aucune copie sur le disque. La racine du conteneur peut donc rester en lecture seule.
- **`maxmemory 80mb` pour un pod limité à 128 Mio** : Redis ne compte pas toute la mémoire qu'il prend. Mesuré plein,
  le 28/12/2026 avec l'image Debian : 80 Mio comptés par Redis, 94 pour le conteneur, 106 au plus.
- **`allkeys-lru`** : plein, Redis efface ce qui a servi il y a le plus longtemps. C'est le réglage que sa documentation
  conseille par défaut.
- **L'avertissement « Memory overcommit must be enabled »** au démarrage est normal : il ne compte que pour une sauvegarde,
  et il n'y en a pas.

### Les droits du compte

`-@all +@read +@write -@scripting +@connection -@dangerous +info`. Chaque commande du tableau a été contrôlée sur un vrai
Redis avec `ACL DRYRUN`, qui dit si le compte y a droit sans la lancer ; 13 ont aussi été lancées avec ce compte (essai 2) :

| Passent | Refusées |
|---|---|
| Celles du client .NET : `HMGET`, `HGET`, `HSET`, `HMSET`, `EXPIRE`, `PEXPIRE`, `UNLINK`, `DEL`, `PING`, `ECHO`, `CLIENT SETNAME` | L'administration : `CONFIG`, `ACL`, `SHUTDOWN`, `SAVE`, `MONITOR`, `DEBUG`, `MODULE`, `REPLICAOF`, `CLIENT KILL` |
| `GET`, `SET`, `INFO` | Tout effacer ou tout lister : `FLUSHALL`, `FLUSHDB`, `KEYS` |
| `SCAN`, `RANDOMKEY`, `RENAME`, sans gravité : ce Redis ne sert qu'à Catalog | Les scripts : `EVAL`, `SCRIPT`, `FCALL`, `FUNCTION` |

- **`-@scripting` est nécessaire** : sans lui, `FUNCTION LOAD`, `FLUSH`, `DELETE` et `RESTORE` passaient, parce que Redis
  les range aussi dans `@write`.
- **`+info` s'ajoute à part** : Redis range `INFO` dans `@dangerous`, mais le client .NET y lit la version, et on y lit les
  mesures du cache.
- **Pour essayer un droit, garder les arguments** : sans eux, Redis répond « wrong number of arguments » avant de regarder
  les droits.
- **Le mot de passe n'est pas dans `redis.conf`** : Redis accepte son empreinte SHA-256 à la place.

### Les délais du client .NET

Ils se règlent dans l'adresse : `redis.clientOptions`, dans [`infra/data/values.yaml`](../../infra/data/values.yaml).

| Option | Par défaut | Ce qu'elle fait |
|---|---|---|
| `abortConnect` | `true` | À `false`, Catalog démarre même si Redis manque |
| `connectRetry` | 3 | Le nombre d'essais à la première connexion |
| `connectTimeout` | 5 000 ms | La durée d'un essai |
| `syncTimeout` | 5 000 ms | L'attente d'une réponse. `asyncTimeout` prend la même valeur |
| `tiebreaker`, `configChannel` | remplis | Vides, ils évitent une lecture et un abonnement à chaque connexion |

- **Pas de virgule dans le mot de passe** : elle sépare les options.
- **`FailFast` ne se règle que dans le code** (`BacklogPolicy.FailFast`) : Redis coupé, les commandes échouent tout de suite
  au lieu d'attendre leur délai.

### Ce que fait `HybridCache`

`HybridCache` est le cache de .NET : d'abord la mémoire de chaque copie de Catalog, puis Redis, que toutes partagent.

- **Une erreur de Redis à la lecture compte comme « pas en cache »** : Catalog lit alors sa base. Une erreur à l'écriture ne
  change pas la réponse.
- **Chaque échec est écrit dans le journal de Catalog**, au niveau `Error` : « Cache backend read failure. » ou « write
  failure ». C'est la seule trace d'un mauvais mot de passe (essai 11).
- **`RemoveAsync` laisse passer l'erreur** : à entourer d'un `try`.
- **Ne pas lui donner le jeton d'annulation de la requête.** Plusieurs requêtes attendent la même lecture : si la première
  s'en va, celles qui attendent reçoivent une erreur (`ObjectDisposedException`, essayé).
- **Ne pas mettre Redis dans `/health/ready`** : Catalog sortirait du trafic pour un cache dont il peut se passer.
- **Un prix changé reste ancien** jusqu'à la fin de la durée de l'entrée, et Order fige ce prix dans la commande (D-17). Une
  entrée effacée dans Redis reste encore dans la mémoire des autres copies.

### Essais faits sans cluster (26/12/2026)

Les essais 1, 2, 4 et 5 sont faits par un script local, pas dans le dépôt, qui lit l'image, le compte et les limites dans le
chart rendu par Helm. L'essai 3 est fait dans une copie de Catalog, avec un vrai Redis, ces droits et ces délais ; les paquets sont
`Microsoft.Extensions.Caching.Hybrid` 10.11.1 et `Microsoft.Extensions.Caching.StackExchangeRedis` 10.0.16.

| # | Essai | Résultat |
|---|---|---|
| 1 | Démarrer avec le `redis.conf` du chart, compte 999, racine en lecture seule, sans capacité | Répond en 0,3 s, aucune erreur, 4,6 Mio au repos |
| 2 | 5 commandes du cache et 8 commandes interdites, avec le vrai compte ; puis sans compte | Les 5 passent, les 8 rendent `NOPERM` ; sans compte, `NOAUTH` |
| 3 | Couper Redis pendant que Catalog lit | Tableau suivant : aucune erreur, jamais plus de 0,9 s |
| 4 | Écrire 120 Mo pour une limite de 80 | 3 949 valeurs effacées, 106 Mio au plus sur 128, jamais relancé |
| 5 | `helm lint --strict`, rendu des deux charts, Trivy | Seul Catalog reçoit l'adresse, pas sa migration. Aucun constat HIGH ou CRITICAL sur la configuration ; l'image en a (plus haut) |

| Essai 3 : la lecture la plus lente | Première | Les suivantes |
|---|---|---|
| Redis absent, délais du chart, avec `FailFast` | 503 ms | 0 à 2 ms |
| Redis absent, délais par défaut, avec `FailFast` | 7,2 s, ou 15 s si l'adresse ne répond pas du tout | 0 à 2 ms |
| Redis figé ou arrêté en route, sans `FailFast` | 0,9 s | 0,9 s à chaque fois |
| Redis figé en route, avec `FailFast` | 0,9 s | 0,9 s pour deux autres environ (`DÉDUIT` : 45 lectures en 7 s au lieu de 70), puis moins de 1 ms |
| Redis arrêté en route, avec `FailFast` | 1 ms | moins de 1 ms |

- **`FailFast` fait la différence** : sans lui, chaque lecture attend 0,9 s tant que Redis manque. Mesuré avec un Redis coupé en
  route ; pas mesuré quand il est absent dès le départ.
- **Redis revenu, il sert à nouveau** sans redémarrer Catalog. Démarré après Catalog : pareil, au bout de 1,1 s (avec
  `FailFast`).
- **Deux copies de Catalog partagent bien la carte** par Redis : la base n'est lue qu'une fois.

### Essais dans le cluster

Faits le 26/12/2026, puis refaits le 28 avec l'image Debian et le vrai cache de Catalog (GF-106), sauf l'essai 10. Ils
tournent sur un cluster jetable de 4 CPU et 6 144 Mio, avec Catalog, Order, Payment, Notification, la gateway et Keycloak.

| # | Essai | Résultat |
|---|---|---|
| 6 | Installer, relancer le script, effacer le Secret et relancer | Même mot de passe et même pod à la relance. Après l'effacement, les deux changent et le script finit bien |
| 7 | [Mesurer le cache](../../infra/data/README.md#mesurer-le-cache), puis [le vider](../../infra/data/README.md#vider-le-cache) | Les deux compteurs s'affichent. Redémarré, Redis est vide et ils repartent de zéro |
| 8 | Joindre le port 6379 du PC et celui de l'adresse du cluster, tunnel ouvert | Refusé pour les deux |
| 9 | Catalog sans le Secret, Redis arrêté, puis Catalog redémarré sans Redis | La carte répond et la commande est créée, à chaque fois. Redis arrêté : 20 lectures sur 20 en 0,2 s au plus |
| 10 | La CD sur la branche | Verte ([run 52004904083](https://github.com/GoodFood-Alexis-Lukas-Gabriel/goodfood/actions/runs/52004904083)) : Redis prêt, comme les dix autres pods, sans redémarrage |
| 11 | Le vrai cache de Catalog : Redis en marche, puis avec un mot de passe que Catalog n'a pas encore, puis figé 40 s. Une lecture par seconde | Redis sert des lectures, et aucune n'échoue dans les trois cas. Redis figé : 503 ms pour la première, 57 ms au plus pour les 40 suivantes |

- **Changer le mot de passe de Redis demande de redémarrer Catalog.** D'ici là, il répond sans Redis, et son journal le dit
  (« Cache backend read failure »).
- **Au repos, Redis prend 6m de processeur et 4 Mio.**
- **Mis à 0 copie à la main, Redis revient à une copie quand on relance le script** (vu deux fois). Kubernetes n'inscrit
  personne comme propriétaire du nombre de copies quand il vaut 0, donc Helm le reprend. À 2 copies, il inscrit `kubectl` et
  Helm s'arrête : « conflict with "kubectl" with subresource "scale" using apps/v1: .spec.replicas ».

### La place dans le cluster

Redis demande 25m de processeur et 64 Mio, pour une limite de 250m et 128 Mio, sur un poste comme dans la CD.

- **Sur un poste** : les totaux avec Redis sont dans la note sur la
  [montée en charge](kubernetes-autoscaling.md#combien-de-copies).
- **Dans la CD** (calculé) : nos pods demandent 300m de processeur. Il y en aurait 1 050m de libres si le runner n'avait que
  2 CPU ; il en a 4 depuis que le dépôt est public. Redis à sa limite, le nœud monte à 2 368 Mio sur 3 072.

### Mesurer ce que le cache apporte

- **`keyspace_hits / (keyspace_hits + keyspace_misses)`** donne la part des lectures que Redis a servies. Ce n'est pas la part
  des réponses venues du cache : celles que chaque copie de Catalog garde en mémoire ne vont pas jusqu'à Redis.
- **Trois passages de charge**, pas deux : sans cache, avec la mémoire des copies seule, puis avec Redis. Sinon, un gain dû à la
  mémoire serait attribué à Redis.

## Sources

Lues le 26/12/2026.

- Redis 8.12.2 : [version](https://github.com/redis/redis/releases/tag/8.12.2) et son code (`redis.conf`, `src/acl.c`,
  `src/commands/`) ; [licences](https://redis.io/legal/licenses/) ;
  [effacement quand la mémoire est pleine](https://redis.io/docs/latest/develop/reference/eviction/) ;
  [questions courantes](https://redis.io/docs/latest/develop/get-started/faq/).
- L'image : [Docker Hub](https://hub.docker.com/_/redis) (dates et tailles) et
  [le `Dockerfile` Alpine](https://github.com/redis/docker-library-redis/tree/ae96fe2ac06329a341cbb410ee722c05b4061566/alpine).
- [Valkey](https://hub.docker.com/r/valkey/valkey).
- Le client .NET : [StackExchange.Redis 2.7.27](https://github.com/StackExchange/StackExchange.Redis/tree/2.7.27) et
  [le cache Redis d'ASP.NET Core](https://github.com/dotnet/aspnetcore/tree/v10.0.16/src/Caching/StackExchangeRedis/src).
- `HybridCache` :
  [son code](https://github.com/dotnet/extensions/tree/4ce23635cd1397ca82f7bc4e1acaa5eb4a79fb53/src/Libraries/Microsoft.Extensions.Caching.Hybrid).
- Trivy 0.70.0, la version de la CI, lancé sur les deux images le 26/12/2026, puis le 28.

## Limites

- **Trivy ne lit que les paquets du système** : il ne dit rien des failles de Redis lui-même.
- **L'essai 3 n'est pas le code de GF-106** : une copie de Catalog, avec une base en mémoire, sur un PC. Le vrai code est dans
  l'essai 11.
- **Une panne de Redis n'est essayée que sans charge.** Au pic, Catalog est à sa limite de processeur : une lecture de Redis
  pourrait dépasser 250 ms et compter comme « pas en cache » (`DÉDUIT`).
- **La sonde regarde seulement si le port est ouvert**, comme celle de RabbitMQ : un Redis figé peut rester « prêt ». Catalog
  attend alors son délai.
- **Les versions bougent** : relire la liste des images avant de monter Redis. Une autre version du client .NET peut envoyer
  d'autres commandes.

## Pourra resservir pour

Changer le cache de Catalog, mettre les mesures de Redis dans Prometheus, GF-80 (test de charge), GF-110 (contrôle des images
prises toutes faites) et la panne de Redis de la [stratégie de tests](../test-strategy.md).
