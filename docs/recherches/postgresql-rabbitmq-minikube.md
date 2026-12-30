# PostgreSQL et RabbitMQ dans Minikube, pour le déploiement en une commande

Piste, pas une décision (voir le README de ce dossier). Ce qui a été retenu pour GF-65 est dans [`infra/data/`](../../infra/data/README.md), avec ses raisons dans le [livret](../livret-scrum.md), D-35 et D-37.

## Question

Le 22/12/2026, pour GF-65, GF-67 et GF-72. Une instance PostgreSQL pour tous ou une par service ? Comment installer PostgreSQL et RabbitMQ, créer les bases et les comptes, et fournir les Secrets sans rien écrire dans Git ? « Charts de Catalog et d'Order » désigne ceux des PR #33 et #37, ouvertes le 22/12 et pas encore fusionnées au moment des essais. Essayé sur un cluster jetable les 22 et 23/12/2026.

## Réponse

### À régler en premier : les migrations partent avant la base

- Les charts de Catalog et d'Order lancent leur `Job` de migration en hook `pre-install,pre-upgrade` (`templates/migration-job.yaml`).
- Un hook `pre-install` passe avant la création de toute ressource ordinaire ([doc Helm](https://helm.sh/docs/topics/charts_hooks/)). Si PostgreSQL est dans le même chart parent, à la première installation le `Job` ne trouve pas de base, épuise ses essais et l'installation échoue (essayé).
- Mettre PostgreSQL lui-même en hook ne suffit pas : Helm n'attend la fin que des `Job` et des `Pod` en hook ([Helm 4.3.3, `statuswait.go`](https://github.com/helm/helm/blob/v4.3.3/pkg/kube/statuswait.go)), et `helm uninstall` ne retire pas les ressources d'un hook.

**Retenu : deux releases**, les bases et RabbitMQ d'abord, les services ensuite. Les autres façons, et ce que chacune a donné à l'essai : [note sur le chart parapluie](helm-umbrella-chart.md).

### PostgreSQL : une instance ou une par service

Mesuré le 22/12 avec `postgres:17-alpine` (17.12), plafond 512 Mio, hors cluster : **20 Mio** au repos, vide (`docker stats`) ; 53 Mio avec trois bases, après les créations. Avec le cache disque, le cgroup compte 113 puis 179 Mio. La mémoire en charge n'est pas mesurée.

| | Une instance, une base et un compte par service | Une instance par service |
|---|---|---|
| Mémoire au repos dans le cluster, avec Catalog et Order | 49 Mio | 28 Mio chacune |
| Isolation | `REVOKE CONNECT … FROM PUBLIC` et un propriétaire par base : essayé, `catalog` est refusé sur `order`. La base `postgres` reste ouverte à tous tant qu'on ne la ferme pas | totale sans SQL : essayé, `catalog` est refusé par l'instance d'Order. Le compte de `POSTGRES_USER` est superutilisateur de son instance |
| Panne | tous les services SQL tombent | un seul |
| Remise à zéro d'un service | `DROP DATABASE … WITH (FORCE)` puis rejouer le script (essayé) | `DROP SCHEMA public CASCADE`, puis relancer la migration (essayé). Supprimer le pod et son disque ne suffit pas toujours : [minikube peut rendre l'ancien dossier](minikube-bootstrap.md#le-disque-dun-pod-peut-revenir) |
| À écrire | un script SQL et de quoi le rejouer | une ligne par base dans les valeurs du chart |

Les deux respectent « une base par service » (`.claude/rules/poc-rules.md`) et GF-72. `docs/architecture-technique.md` dit « isolées logiquement » : une instance par service va plus loin. **Retenu : une instance par service**, pour n'avoir aucun script à écrire avant le rendu, et pour qu'une base coupée n'arrête pas les autres services. La mémoire ne départage pas. Si l'équipe veut un compte sans droit de superutilisateur, il faut un script dans les deux cas, et l'instance unique redevient la plus simple.

### Installer

- **Image officielle dans un petit chart à nous : retenu.** `postgres:17.12-alpine` : la majeure des tests de Catalog et d'Order, avec sa version entière pour que chaque poste ait la même. 17 est maintenue jusqu'au 8/11/2029 ; la dernière majeure est la 19 ([versions](https://www.postgresql.org/support/versioning/), lu le 22/12). Essayé : compte 70, racine en lecture seule, disque de la classe `standard` de minikube, prête en 4 s.
- **Bitnami : écarté.** Depuis le 28/08/2025, seul un jeu réduit d'images reste gratuit, à l'étiquette `latest`, « pour le développement » ; les charts publiés ne sont plus mis à jour et peuvent ne pas se déployer sans changer les images ([annonce](https://github.com/bitnami/charts/issues/35164), lue le 22/12).
- **Opérateurs : écartés.** CloudNativePG (1.31.0, 10/12/2026) et RabbitMQ Cluster Operator (2.23.3, 11/11/2026) sont vivants, mais ajoutent un contrôleur et des CRD à installer avant le chart. Leur mémoire n'a pas été cherchée.

**Un StatefulSet demande `podManagementPolicy: Parallel`**, même avec un seul pod. Sans cette ligne, un pod cassé par une mise à jour n'est pas remplacé, même une fois le chart corrigé ([doc de Kubernetes](https://kubernetes.io/docs/concepts/workloads/controllers/statefulset/#forced-rollback)). Avec elle, il l'est, sans rien supprimer à la main : essayé avec une base dont l'image n'existe pas, et avec un droit RabbitMQ mal écrit. À poser dès le début : elle ne se change plus après la première installation.

### Bases et comptes avec une instance partagée

Pas retenu ; gardé pour le jour où une seule instance serait préférée.

- `/docker-entrypoint-initdb.d` ne s'exécute que sur un volume vide ([doc de l'image](https://github.com/docker-library/docs/blob/master/postgres/README.md)). Un service ajouté ensuite n'aurait pas sa base.
- Script rejouable, essayé deux fois de suite sans erreur, lancé par `psql -v svc=… -v pw=…` sur son entrée standard (un `Job` en hook, ou `kubectl exec`) :

```sql
SELECT format('CREATE ROLE %I LOGIN', :'svc') WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = :'svc') \gexec
ALTER ROLE :"svc" PASSWORD :'pw';
SELECT format('CREATE DATABASE %I OWNER %I', :'svc', :'svc') WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = :'svc') \gexec
REVOKE CONNECT, TEMPORARY ON DATABASE :"svc" FROM PUBLIC;
```

### RabbitMQ

Image officielle `rabbitmq:4.4.2-management`, dans le même chart que les bases. Fin du support communautaire de la 4.4 : 31/07/2027 (recherche web du 22/12, page [Release Information](https://www.rabbitmq.com/release-information) non relue en détail). Order teste avec `rabbitmq:4-management-alpine`.

**Garder les messages demande un disque et un nom de nœud fixe.** Essayé : un message durable dans une file durable, puis le pod supprimé.

| Disque | Nom de nœud | Le message |
|---|---|---|
| aucun (`emptyDir`) | par défaut | perdu |
| un disque | par défaut (`rabbit@<pod>`) | perdu : chaque pod commence un nouveau dossier |
| un disque | fixe (`RABBITMQ_NODENAME=rabbit@localhost`) | gardé |

**Les comptes viennent d'un fichier de définitions** (vhost, comptes, mots de passe, droits), que RabbitMQ importe à son démarrage (`definitions.import_backend = local_filesystem`, `definitions.local.path`, [doc](https://www.rabbitmq.com/docs/definitions)). Retenu : Helm le fabrique et le range dans un Secret, monté dans le pod.

- Un nœud neuf qui importe ne crée ni le vhost ni le compte par défaut : y mettre `/` et un administrateur.
- Le port ne s'ouvre qu'une fois le fichier importé : une sonde sur ce port suffit.
- **Le fichier l'emporte sur un compte qui existe déjà.** Un mot de passe changé dans le fichier remplace l'ancien au redémarrage : l'ancien est refusé, les files et les messages restent (essayé). La doc dit pourtant : « The definitions in the file will not overwrite anything already in the broker. » Pas essayé pour une file ou un échange dont les réglages changent.
- Il n'est lu qu'au démarrage : un compte ajouté doit recréer le pod. Une empreinte du fichier, en annotation du pod, s'en charge.
- Un compte retiré du fichier reste dans RabbitMQ (essayé) : le supprimer dans la console.
- Le mot de passe peut y être en clair (`password`) ou déjà haché (`password_hash`, base64 de `sel (4 octets) + SHA-256(sel + mot de passe)`, [doc](https://www.rabbitmq.com/docs/passwords)). Retenu : en clair, puisque le Secret du service le contient aussi. Essayé : accepté pour un compte neuf comme pour un compte qui existe, et absent du journal. Au niveau `debug`, RabbitMQ n'écrirait que sa longueur (source plus bas).
- Un droit mal écrit empêche RabbitMQ de démarrer. « Failed to set permissions for user … », une cinquantaine de lignes avant la fin du journal, nomme le compte.
- En lettres et chiffres seulement (essai 8 de GF-61), parce qu'il passe dans une adresse `amqp://` : `randAlphaNum 32`.
- Écarté : `rabbitmqctl` après le démarrage. `add_user` à rendre rejouable, comptes perdus sans disque, et sous Git Bash `-p /` est transformé en chemin Windows ([MSYS2](https://www.msys2.org/docs/filesystem-paths/)).

**Droits d'`order-service`**, tirés de `RabbitMqTopology.cs` et essayés :

```text
configure ^(goodfood\.(events|commands|dlx)|order-service\.commands(\.retry|\.dlq)?)$
write     ^(amq\.default|goodfood\.(events|dlx)|order-service\.commands(\.dlq)?)$
read      ^(goodfood\.(commands|dlx)|order-service\.commands(\.retry)?)$
```

Order crée ses trois échanges et ses trois files, sans un refus. Avec le même compte, créer une autre file ou un autre échange et publier dans `goodfood.commands` sont refusés (403). Les mêmes droits, à son nom, suffisent à Payment (code de la PR #46) : réponse publiée, nouvel essai par `.retry`, message illisible mis en `.dlq`, sans un refus. Droits de `notification-service` : ceux de l'essai 7 de GF-61.

**`configure` laisse aussi supprimer** ce qu'il laisse créer ([doc](https://www.rabbitmq.com/docs/access-control#authorisation)) : un service peut donc supprimer un échange commun. Essayé avec le compte de Payment, en demandant de supprimer `goodfood.commands` seulement s'il ne sert pas : RabbitMQ répond qu'il sert (406), pas que le droit manque (403).

**Un service refusé reste « prêt »** : sa sonde ne regarde que sa base, donc `helm --wait` ne voit rien. Ce qui prouve qu'il marche, c'est un lecteur sur sa file. Trois refus essayés avec Order, tous invisibles sur le pod : `access_refused` (droit de lire oublié), `login refused` (mot de passe changé), `precondition_failed` (délai de `.retry` changé alors que la file existe).

**Le refus se lit dans le journal de RabbitMQ**, qui nomme le compte, l'opération et la ressource. RabbitMQ contrôle le droit avant l'existence de l'échange : un « not found » (404) veut dire que le droit est bon.

**Files créées d'avance : écarté** (D-37). Order publie même si aucune file n'écoute, et le fichier de définitions pourrait déclarer celle d'un autre service. Mais ses réglages devraient rester identiques à ceux du code, sinon `precondition_failed`.

### MongoDB, pour Delivery

Ajouté le 24/12/2026 (GF-55), sur le modèle de PostgreSQL : [`infra/data/templates/mongodb.yaml`](../../infra/data/templates/mongodb.yaml).

- **Image** : `mongo:8.0.40`, la majeure des tests de Delivery. Compte 999 ([Dockerfile](https://github.com/docker-library/mongo/blob/master/8.0/Dockerfile)). Elle démarre avec la racine en lecture seule, un disque sur `/data/db` et un `emptyDir` sur `/tmp`.
- **Un compte limité, sans administrateur** : l'image n'active le mot de passe que si on lui donne un compte administrateur ; sinon, il faut lui passer `--auth`. Un script de `/docker-entrypoint-initdb.d` crée alors le seul compte du service, une seule fois, sur un disque vide ([docker-entrypoint.sh](https://github.com/docker-library/mongo/blob/master/8.0/docker-entrypoint.sh)).
- **Droit `readWrite`** : il suffit pour créer les index ([rôles](https://www.mongodb.com/docs/manual/reference/built-in-roles/)). Le compte est cherché dans la base nommée à la fin de l'adresse, `admin` si elle manque ([adresse de connexion](https://www.mongodb.com/docs/manual/reference/connection-string/)).
- **Sonde par le réseau** : pendant la création du compte, le serveur provisoire n'écoute que sur 127.0.0.1.
- **Essayé** dans la CD ([run 51550649299](https://github.com/GoodFood-Alexis-Lukas-Gabriel/goodfood/actions/runs/51550649299)), sur un cluster neuf : MongoDB et Delivery prêts, file de Delivery lue. Pas essayé : une seconde installation sur le même disque, ni la perte du pod.

### Les Secrets

| | Script (`kubectl create secret` s'il manque) | Helm (`randAlphaNum` + `lookup`) |
|---|---|---|
| Seconde installation | gardé | gardé, grâce à `lookup` (essayé) |
| Après `helm uninstall` | gardé | gardé avec l'annotation `helm.sh/resource-policy: keep` (essayé) |
| `helm template`, `--dry-run` | sans effet | `lookup` rend vide : autre valeur à chaque rendu ([doc](https://helm.sh/docs/chart_template_guide/functions_and_pipelines/)) ; sauf `--dry-run=server` |
| Runner de la CD | une étape avant Helm | rien à ajouter |
| Windows avec Git Bash | `openssl` à vérifier | rien |
| `Job` en hook `pre-install` | le Secret existe déjà | il existe aussi, s'il vient d'une release installée avant ; sinon, il doit lui aussi être un hook |

**Retenu : Helm pour les mots de passe entre nos pods, le script pour le reste.** Les bases et RabbitMQ ont leur propre release : leurs Secrets existent avant les migrations. Une même valeur va dans la chaîne de connexion du service et dans sa base. Ce qui vient d'ailleurs, comme le jeton GHCR ([note](ghcr-private-images.md)), passe par la fonction `create_secret` de `deploy-goodfood.sh`.

Ce que ça laisse : Helm garde ces mots de passe dans l'historique de la release, un Secret du namespace, et certaines de ses options les affichent ([note](helm-umbrella-chart.md#5---wait-dans-helm-4)).

Pour un Secret dont la valeur change, écrire `data` et `b64enc` : « The `stringData` field for a Secret does not work well with server-side apply » ([doc de Kubernetes](https://kubernetes.io/docs/concepts/configuration/secret/)), et Helm 4 écrit côté serveur.

### La place dans le cluster

- **Mémoire au repos** (`kubectl top`) : PostgreSQL 28 Mio par instance, RabbitMQ 117, Catalog 58, Order 84, soit 315 Mio pour ces cinq pods. Le nœud entier : 1 259 Mio, donc 944 pour le cluster vide. Pic de RabbitMQ : 251 Mio sous 512 (essais de GF-95). Refait avec le chart d'`infra/data` sur un cluster neuf : 320 Mio pour les cinq pods, mais 1 047 pour le nœud. Ce total bouge d'un essai à l'autre ; les calculs qui suivent gardent la mesure la plus haute.
- **La CD n'a que 3 072 Mio** (5 120 depuis la supervision, GF-78). Sous ce plafond, posé dès la création du cluster, les cinq pods s'installent en 26 s (nos images déjà dans le nœud), sans processus tué. Si chaque pod allait à sa limite, il en resterait 592 ; avec Keycloak, la gateway et Notification en plus, il en manquerait 1 328 (`CALCULÉ` : 3 072 − 944, puis − 1 536 ou − 3 456 de limites).
- **CPU** : les pods du système en demandent 950m. Des 2 CPU du runner, il reste donc 1 050m pour les nôtres, d'où les demandes plus basses des fichiers `values-cd.yaml` : 150m pour ces cinq pods, 200m avec Payment et sa base.

## Sources

Liens ci-dessus. Dépôt : `.claude/rules/poc-rules.md`, `docs/architecture-technique.md`, `docs/cadrage-poc.md` (GF-65, GF-72), `.github/workflows/cd.yml`. Branches d'Alexis : `infra/helm/charts/`, `apis/asyncapi/`, code d'Order et de Catalog. Essais de GF-61 et GF-95 (rapports locaux de séance, non commités).

Code lu le 23/12/2026 :

- RabbitMQ 4.4.2, [`deps/rabbit/src/`](https://github.com/rabbitmq/rabbitmq-server/tree/v4.4.2/deps/rabbit/src) : `rabbit_auth_backend_internal.erl` l.800-867 (compte existant mis à jour, mot de passe en clair accepté), l.294, l.398 et l.425 (seule la longueur du mot de passe est écrite) ; `rabbit.erl` l.1084-1101 (définitions, puis ouverture du port), l.1248-1258 (pas de compte par défaut) ; `rabbit_channel.erl` l.904-923 (journal d'un refus), l.1332-1333 (droit contrôlé avant l'échange) ;
- Kubernetes 1.37.0, [`pkg/`](https://github.com/kubernetes/kubernetes/tree/v1.37.0/pkg) : `controller/statefulset/stateful_set_control.go` l.476-480 et l.875-889 (pod cassé d'un StatefulSet), `apis/apps/validation/validation.go` l.264 (`podManagementPolicy` figé).

Essais : 22 et 23/12/2026, sur un cluster Minikube jetable (Kubernetes v1.37.0, driver docker, Helm 4.3.3), images de Catalog, d'Order et de Payment construites depuis leurs branches. Hors cluster : conteneur jetable `gf65-postgres-check`, supprimé.

## Limites

- Les deux messages perdus du tableau des disques l'ont été avec un `Deployment`, avant le StatefulSet retenu.
- Keycloak n'est pas compté parmi les bases : son stockage relève de GF-30.
- `openssl` dans Git Bash : `NON VÉRIFIÉ`.
- La CD elle-même n'a pas été essayée : ses étapes ont été rejouées sur un poste, avec nos images déjà dans le nœud.

## Pourra resservir pour

GF-65 (chart parent), GF-67 (Secrets), GF-70 (comptes du broker), GF-72 (bases, remise à zéro), GF-63 et GF-68.
