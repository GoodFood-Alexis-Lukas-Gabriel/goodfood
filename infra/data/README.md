# Les bases, RabbitMQ et Redis dans le cluster

Ce chart installe ce qui doit répondre avant les services : une instance PostgreSQL par service,
MongoDB pour Delivery, et RabbitMQ, par lequel les services s'envoient leurs messages. Il installe
aussi Redis, le cache de Catalog.
[`deploy-goodfood.sh`](../minikube/README.md#déployer) l'installe donc en premier, dans sa propre release
Helm (décisions D-35, D-37 et D-51 du [livret](../../docs/livret-scrum.md)).

Les mots de passe sont tirés au hasard à la première installation, puis gardés. Les Secrets et les disques
restent même après `helm uninstall` : réinstaller retrouve les données et les messages. Seul
`minikube delete` efface tout.

## Les bases PostgreSQL

Une instance par service : une base coupée n'arrête pas les autres. Pour chaque ligne de `databases`, dans
[`values.yaml`](values.yaml), le chart crée trois objets du même nom, par exemple `catalog-db` :

| Objet | Ce qu'il apporte |
|---|---|
| Secret | Quatre clés : `database`, `username`, `password`, et `connection-string` pour un service .NET |
| Service | L'adresse de la base dans le cluster : `catalog-db`, port 5432 |
| StatefulSet | PostgreSQL, dans le pod `catalog-db-0`, avec son disque |

### Ajouter une base

Une ligne de plus sous `databases`, puis relancer `deploy-goodfood.sh`. Par exemple, pour Payment :

```yaml
  payment-db: payments
```

À gauche, le nom du Secret que lit le chart du service. À droite, le nom de la base et de son compte.

## MongoDB

La base de Delivery, seul service à s'en servir. Ses réglages sont sous `mongodb`, dans
[`values.yaml`](values.yaml).

| Objet | Ce qu'il apporte |
|---|---|
| Secret `delivery-mongodb` | Quatre clés : `database`, `username`, `password`, et `uri`, l'adresse complète que lit le service |
| Service `delivery-mongodb` | L'adresse de la base dans le cluster : `delivery-mongodb`, port 27017 |
| ConfigMap `delivery-mongodb-init` | Le script qui crée le compte de Delivery, à la création du disque seulement |
| StatefulSet `delivery-mongodb` | MongoDB, dans le pod `delivery-mongodb-0`, avec son disque |

Le compte de Delivery lit et écrit dans sa base, sans plus. Il n'y a pas de compte administrateur : si le
Secret est effacé, la base garde l'ancien mot de passe, et aucun compte ne peut lui donner le nouveau, comme on
le fait [pour PostgreSQL](#redonner-à-une-base-le-mot-de-passe-de-son-secret). Le plus simple est alors un cluster
neuf : `minikube delete`, puis `deploy-goodfood.sh`. Supprimer seulement le disque de MongoDB ne suffit pas : après
un arrêt du cluster, minikube le rend
[avec son ancien contenu](../../docs/recherches/minikube-bootstrap.md#le-disque-dun-pod-peut-revenir).

## RabbitMQ

| Objet | Ce qu'il apporte |
|---|---|
| Un Secret par compte, par exemple `order-rabbitmq` | Trois clés : `username`, `password`, et `uri`, l'adresse complète que lit le service |
| Service `rabbitmq` | L'adresse dans le cluster : `rabbitmq`, port 5672 |
| StatefulSet `rabbitmq` | RabbitMQ, dans le pod `rabbitmq-0`, avec son disque |

Chaque service crée ses files à son démarrage. Leurs noms suivent la règle
d'[`apis/asyncapi/`](../../apis/asyncapi/README.md) : ils commencent par celui du service.

### Ajouter un compte

Une entrée de plus sous `rabbitmq.accounts`, puis relancer `deploy-goodfood.sh`. Elle porte le nom du
service. Par exemple, pour Payment, qui reçoit des commandes et publie des événements comme Order :

```yaml
    payment-service:
      secret: payment-rabbitmq
      configure: '^(goodfood\.(events|commands|dlx)|payment-service\.commands(\.retry|\.dlq)?)$'
      write: '^(amq\.default|goodfood\.(events|dlx)|payment-service\.commands(\.dlq)?)$'
      read: '^(goodfood\.(commands|dlx)|payment-service\.commands(\.retry)?)$'
```

Un service qui fait autre chose demande d'autres droits
([règle de RabbitMQ](https://www.rabbitmq.com/docs/access-control#authorisation)) :

| Ce que fait le service | `configure` | `write` | `read` |
|---|---|---|---|
| Créer une file ou un échange | la file ou l'échange | | |
| Créer une file qui renvoie ses messages refusés vers un échange | la file | cet échange | la file |
| Relier sa file à un échange | | la file | l'échange |
| Lire sa file | | | la file |
| Publier | | l'échange | |

RabbitMQ redémarre pour lire le nouveau compte ; les files et les messages restent. Retirer une entrée ne
retire pas le compte : le supprimer aussi [dans la console](#ouvrir-la-console-de-rabbitmq).

## Redis, le cache de Catalog

Redis garde en mémoire ce que Catalog a déjà lu dans sa base, et le partage entre ses copies. S'il manque ou
s'arrête, Catalog marche sans lui. Les durées et le code sont dans le
[README de Catalog](../../services/catalog-service/README.md#cache).

| Objet | Ce qu'il apporte |
|---|---|
| Secret `catalog-redis` | Quatre clés : `username`, `password`, `connection-string`, l'adresse complète que reçoit Catalog, et `redis.conf`, le fichier que lit Redis |
| Service `catalog-redis` | L'adresse dans le cluster : `catalog-redis`, port 6379 |
| Deployment `catalog-redis` | Redis, dans un seul pod, sans disque : redémarré, il est vide |

- **Le compte `catalog`** lit, écrit et efface des entrées, et lit les mesures. Il ne peut ni tout effacer
  d'un coup, ni changer un réglage, ni lancer un script. Le compte par défaut, sans mot de passe, est coupé.
- **Les délais du client .NET** sont dans l'adresse (`redis.clientOptions`, dans [`values.yaml`](values.yaml)).
  Ils sont courts, parce qu'Order abandonne Catalog après 5 secondes.
- **Changer le mot de passe ou un délai** :
  [trois étapes](../minikube/README.md#changer-le-mot-de-passe-de-redis).

## Avant de lancer les commandes suivantes

Coller ces lignes une fois dans le terminal, à la racine du dépôt :

```bash
source infra/minikube/cluster-settings.sh
cluster_kubectl() {
  minikube kubectl -p "$GOODFOOD_MINIKUBE_PROFILE" -- \
    --context "$GOODFOOD_MINIKUBE_PROFILE" --namespace "$GOODFOOD_NAMESPACE" "$@"
}
```

Les exemples prennent Catalog et sa base. Pour un autre service, changer `catalog-db` et
`catalog-service`.

## Vider une base

Par exemple pour revenir à `dev` après avoir essayé la migration d'une branche :

```bash
cluster_kubectl exec statefulset/catalog-db -- \
  sh -c 'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" -c "DROP SCHEMA public CASCADE; CREATE SCHEMA public;"'
bash infra/minikube/deploy-goodfood.sh
```

La première commande efface les tables et les données du service ; la seconde relance sa migration, qui
les recrée. Entre les deux, le service se dit encore « prêt », mais il n'a plus de tables.

Pour la base de Catalog, [vider aussi le cache](#vider-le-cache) : il peut garder d'anciennes cartes.

Autre exemple : installer Delivery sur un cluster qui a servi avant son arrivée. La Saga y garde des demandes de livraison,
jusqu'à trois par commande payée, et les enverrait toutes à Delivery, qui créerait une mission par commande. Vider `saga-db`
juste avant cette installation. La Saga oublie alors toutes les commandes, même celles en cours.

## Redonner à une base le mot de passe de son Secret

Un Secret effacé est recréé avec un autre mot de passe, mais la base garde l'ancien sur son disque : elle
refuse alors son service (« password authentication failed »). Lui donner le nouveau, sans rien perdre :

```bash
cluster_kubectl rollout restart statefulset/catalog-db
cluster_kubectl rollout status statefulset/catalog-db
cluster_kubectl exec statefulset/catalog-db -- \
  sh -c 'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" -c "ALTER ROLE CURRENT_USER PASSWORD '\''$POSTGRES_PASSWORD'\''"'
cluster_kubectl rollout restart "deployment/$GOODFOOD_RELEASE-catalog-service"
bash infra/minikube/deploy-goodfood.sh
```

La base et le service redémarrent pour lire le nouveau mot de passe. Depuis son propre pod, PostgreSQL
n'en demande pas : c'est ce qui permet de le changer.

## Vérifier qu'un service n'ouvre pas la base d'un autre

Risque ISOL-1 de la [stratégie de tests](../../docs/test-strategy.md). Ici, le compte de Catalog essaie
d'ouvrir la base d'Order :

```bash
cluster_kubectl exec statefulset/catalog-db -- \
  sh -c 'PGPASSWORD="$POSTGRES_PASSWORD" psql -h order-db -U "$POSTGRES_USER" -d orders -c "select 1"'
```

Attendu : un refus, « password authentication failed for user "catalog" ».

## Vider le cache

```bash
cluster_kubectl rollout restart deployment/catalog-redis
cluster_kubectl rollout status deployment/catalog-redis
cluster_kubectl rollout restart "deployment/$GOODFOOD_RELEASE-catalog-service"
```

Redis repart vide. Catalog redémarre aussi, parce qu'il peut garder sa propre copie en mémoire.

## Vider les missions de Delivery

Après le [pic de midi](../../tests/performance/README.md), chaque commande payée a une mission que personne ne prend. La liste du
livreur montre les 50 plus anciennes : une nouvelle commande n'y apparaît plus. Effacer les missions sans livreur :

```bash
cluster_kubectl exec statefulset/delivery-mongodb -- sh -c 'HOME=/tmp mongosh --quiet \
  "mongodb://localhost/$MONGO_INITDB_DATABASE" --eval "
    db.auth(process.env.SERVICE_USERNAME, process.env.SERVICE_PASSWORD);
    db.deliveries.deleteMany({status: \"AVAILABLE\"})"'
```

Leurs commandes restent en attente de livraison. Deux heures après leur paiement, la Saga les donne à reprendre à la main.

## Mesurer le cache

```bash
cluster_kubectl get secret catalog-redis -o jsonpath='{.data.password}' | base64 -d |
  cluster_kubectl exec -i deployment/catalog-redis -- \
  sh -c 'read -r REDISCLI_AUTH; export REDISCLI_AUTH; redis-cli --user catalog info stats' | grep keyspace
```

`keyspace_hits` compte les lectures que Redis a servies, `keyspace_misses` celles qu'il n'avait pas. Les deux
repartent de zéro quand il redémarre. Une réponse que Catalog tire de sa propre mémoire n'y est pas. Le mot de
passe ne s'affiche pas.

## Arrêter Redis pour essayer sans lui

```bash
cluster_kubectl scale deployment/catalog-redis --replicas=0
# ici, l'essai
cluster_kubectl scale deployment/catalog-redis --replicas=1
```

**Pendant l'essai, ne pas relancer `deploy-goodfood.sh`** : il remet Redis à une copie
([recherche](../../docs/recherches/redis-cache-minikube.md#essais-dans-le-cluster)).

## Ouvrir la console de RabbitMQ

Elle montre les files, leurs messages et leurs lecteurs. Rien ne l'ouvre hors du cluster : on y accède par
un tunnel, qui n'écoute que sur ce PC. La première commande affiche son mot de passe, la seconde ouvre le
tunnel ; garder le terminal ouvert :

```bash
cluster_kubectl get secret rabbitmq-admin -o jsonpath='{.data.password}' | base64 -d; echo
cluster_kubectl port-forward rabbitmq-0 15672:15672
```

Puis aller sur `http://localhost:15672`, avec le compte `admin`.

- **Supprimer une file** : *Queues and Streams*, ouvrir la file, puis *Delete*. Ses messages partent avec
  elle. Son service la recrée, s'il s'en sert encore.
- **Supprimer un compte** : *Admin*, ouvrir le compte, puis *Delete this user*.
