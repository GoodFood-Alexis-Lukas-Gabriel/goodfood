# Helm : le chart parapluie de GF-65

## Question

22/12/2026, pour GF-65 ([cadrage](../cadrage-poc.md), §7.13) : comment une seule commande `helm upgrade --install goodfood infra/helm` peut-elle installer les bases et les services, sachant que les charts de Catalog et d'Order (PR pas encore fusionnées) migrent leur base dans un `Job` en hook `pre-install,pre-upgrade` ? Version : Helm 4.3.3 (`infra/minikube/cluster-settings.sh`). Essayé sur un cluster jetable les 22 et 23/12/2026.

## Réponse

**Retenu : deux releases lancées par un script, les bases puis les services** (façon C ci-dessous ; D-35 du [livret](../livret-scrum.md)). C'est la seule façon essayée qui marche dans les quatre cas.

### 1. L'ordre d'installation : la première installation se bloque

Les hooks `pre-install` de tous les sous-charts passent avant toute ressource ordinaire de la release. Si PostgreSQL est dans la release, le `Job` de migration attend une base qui ne sera créée qu'après sa réussite. L'installation échoue, et relancer la commande ne change rien : `upgrade --install` rejoue d'abord le hook `pre-upgrade`. Essayé : échec après 107 s, puis après 109 s, « failed pre-install: resource Job/…/goodfood-catalog-service-migrate not ready. status: Failed ».

La mise à jour d'une release qui a déjà ses bases ne se bloque pas. Ajouter plus tard un service avec une base neuve se bloque de la même façon (essayé).

| Façon | Change les charts des services ? | Cluster neuf | Mise à jour | Un service et sa base en plus | Cluster neuf, un pod jamais prêt |
|---|---|---|---|---|---|
| Une release, telle quelle | Non | Échoue, au deuxième essai aussi | Jamais atteinte | Échoue | Échoue, comme sans ce pod |
| A. Hook en `post-install,pre-upgrade`, une base par service | Oui, une ligne par chart | Marche, 18 s | La migration passe d'abord (`DÉDUIT`) | Échoue, au deuxième essai aussi | Aucune table. La commande relancée les crée, mais la release reste en échec |
| A bis. Pareil, une instance partagée et un `Job` qui crée les bases | Oui | Échoue (181 s), puis marche | Comme A | Marche | Aucune base. La commande relancée les crée, mais la release reste en échec |
| B. Deux passes : `--no-hooks --wait`, puis la commande normale | Non | Marche, 10 s + 10 s | Le nouveau pod passe **avant** : 9 s avant la fin de la migration | Marche | Aucune table : un script s'arrête à la première passe |
| **C. Deux releases : les bases, puis les services** | Non | Marche, 7 s + 11 s | La migration passe d'abord, finie 3 s avant le nouveau pod | Marche, 4 s + 10 s | Les tables sont là, les autres services tournent |

Écartées sans essai :

- PostgreSQL et un `Job` d'attente en hooks `pre-install`, de poids -10 et -5. Helm n'attend que les `Job` et les `Pod` en hook, d'où le `Job` d'attente. La base sort de la release : ni mise à jour, ni désinstallée. Avec `pre-upgrade` en plus, elle est recréée à chaque fois.
- `migration.enabled: false`, et un `Job` de migration écrit dans le parapluie en `post-install`. Il recopie les `Job` ; à la mise à jour, les nouveaux pods passent avant la migration, comme avec B.
- Un `initContainer` de migration : il migre à chaque pod, ce que le code écarte (HPA).

À savoir :

- **Avec C, un `Job` de migration garde au moins un réessai** (`backoffLimit`). Juste après le retour de `--wait`, le Service d'une base peut encore refuser la connexion pendant environ 1,2 s (vu plusieurs fois ; les règles de `kube-proxy` seraient en retard, `DÉDUIT`).
- **Avec A, un service est prêt avant d'avoir ses tables** : `/health/ready` ne teste que la connexion (`AddDbContextCheck`, qui appelle `CanConnectAsync`), pas le schéma. Vu : Catalog prêt 5 s avant la fin de sa migration, Order 8 s, avec des erreurs « relation "outbox_messages" does not exist » entre les deux.

**Ordre proposé par Helm 4 (HIP-0025) : pas livré dans 4.3.3.** `--wait` n'accepte que `watcher`, `hookOnly` et `legacy` ; ni `ordered` ni `depends-on` dans le code. La proposition est à l'état `draft`, vise un futur format de chart v3, et ses PR sont ouvertes. Elle ne porte pas sur les hooks.

### 2. Sous-charts

- Posé dans `charts/` sans être déclaré : toujours installé (essayé). `condition` et `tags` n'existent que dans `dependencies` : impossible de l'éteindre (essayé).
- **À retenir : ne déclarer un sous-chart que pour pouvoir l'éteindre**, avec `name`, `version` et `condition: <service>.enabled`, sans `repository`. Essayé : installé ou éteint selon la valeur, sans `helm dependency build` ni `Chart.lock`.
- Un chart déclaré mais absent de `charts/` fait échouer la commande (essayé). Un chart présent mais non déclaré reste installé, et `helm lint` le refuse dès que d'autres sont déclarés.
- Avec `repository: file://…`, `helm dependency build` devient obligatoire et crée `Chart.lock` et un `.tgz` (essayé). Inutile ici.
- `helm lint --strict` échoue sur un parapluie sans dossier `templates/` (essayé). `helm template` et `helm upgrade --install` l'acceptent, même sans aucun sous-chart (essayé : code 0, en 38 ms).

### 3. Noms

Les charts n'ont pas de `fullnameOverride` (essayé : sans effet). Un alias ne suffit pas : le nom resterait `goodfood-<alias>`.

- **Le plus court, et retenu** : dans `values.yaml` du parapluie, `order-service.catalog.baseUrl: http://goodfood-catalog-service:8080/`. Ce nom répond depuis un autre pod (essayé). Laisse : le nom de la release est écrit dans les valeurs (DL-32 du livret).
- **Écarté** : un `Service` `catalog-service` de type `ExternalName` dans le parapluie. Le nom se résout (essayé), mais Trivy 0.70.0 le refuse (`KSV-0108`, HIGH), donc la CI aussi. Seul un `.trivyignore`, qui vaut pour tout le dépôt, le fait passer (essayé).

### 4. Images à étiquette mobile

Les charts lisent `.Values.image.tag`, pas `global` : `global.image.tag` est sans effet (essayé). Sans toucher aux charts, `infra/minikube/deploy-goodfood.sh` ajoute un `--set <service>.image.tag=sha-<commit>` par service dont la CD publie l'image (liste de `.github/scripts/detect-modules.sh`), sur les postes comme dans la CD. Ce `--set` change l'image du `Deployment` et celle du `Job`, rien d'autre (essayé). L'étiquette `sha-…` change les pods à chaque commit ; sous une étiquette mobile comme `dev`, Helm ne voit aucun changement et garde l'ancien pod.

Une mise à jour lancée sans aucune valeur reprend les `--set` précédents ; dès qu'on en passe une, il faut les repasser toutes. `--reset-values` l'évite : la commande repart des valeurs des charts (essayé).

### 5. `--wait` dans Helm 4

- Sans `--wait` : stratégie `hookOnly`, seuls les hooks sont attendus. `--wait` seul : `watcher` (suivi des états par kstatus). `legacy` : l'ancienne méthode.
- `--wait-for-jobs` ne concerne que les `Job` ordinaires ; les hooks sont toujours attendus.
- `--atomic` est déprécié, remplacé par `--rollback-on-failure` (désinstalle ou revient en arrière). À éviter pour déboguer : il efface les traces.
- Échec : un hook en échec, ou une ressource pas prête avant `--timeout`. Helm nomme la ressource, mais pas la cause : pour un service en panne, il écrit « not ready. status: InProgress », puis « context deadline exceeded » (essayé).
- Comprendre : `helm status`, `kubectl get events`, `kubectl describe pod`, `kubectl logs job/…-migrate`. Le `Job` raté reste (la suppression ne vise que la réussite). En cas d'échec, le script affiche les pods, les `Job`, les événements d'alerte et les journaux des pods qui ne sont pas prêts.
- **Un chart qui fabrique un Secret** : `--debug`, `--dry-run=server` et `helm get manifest` écrivent ses mots de passe en clair dans le terminal (essayé). `--hide-secret` les cache avec `--dry-run=server` (essayé). Ne pas les utiliser dans la CD.
- **Une installation coupée** laisse la release en attente, et la suivante échoue avec « another operation (install/upgrade/rollback) is in progress ». `helm list --pending` la nomme (Helm 4 n'a plus `helm list -a`) ; `helm uninstall`, puis relancer (essayé).

### 6. Valeurs par environnement

`values.yaml` = le cas du poste, lu sans option ; un fichier de plus par environnement, passé par `-f`, ne contient que les écarts (essayé : seule la clé écrite change). Ne créer un fichier que quand une valeur diffère : GF-65 n'en a qu'un par chart, `values-cd.yaml`, parce que le runner de la CD n'a que 2 CPU. La taille du cluster reste dans `cluster-settings.sh`.

`values.schema.json` : Helm valide les schémas du parapluie et des sous-charts. Un schéma du parapluie attraperait une faute de frappe (`catalog-servce`). Peu utile ici : `required` couvre déjà les valeurs obligatoires.

### 7. Ce que la CI voit d'un chart

Essayé avec Trivy 0.70.0 et les options de `.github/workflows/security.yml` :

- **une valeur obligatoire manque dans un seul sous-chart** : Trivy ne lit plus aucun fichier du parapluie, et rend 0. `helm lint --strict` rend 0 aussi, avec un simple avertissement. Seul `helm template` échoue, d'où le job `charts` de `ci.yml` ;
- **un `Job` en hook n'est pas lu** : `privileged: true` dans une migration passe au vert ;
- un sous-chart non déclaré est lu comme les autres.

## Deux pièges réglés dans GF-65

- **Images privées** : ni les charts ni la CD n'avaient d'`imagePullSecrets`. Le script pose un Secret de registre sur le compte `default` ([note](ghcr-private-images.md)).
- **`cd.yml`** prenait le premier `Chart.yaml` rendu par `find infra/helm` : rien ne garantissait que ce soit le parapluie (`DÉDUIT`). La CD lance maintenant le script, qui nomme `infra/helm`.

## Sources

Code de Helm, tag [v4.3.3](https://github.com/helm/helm/tree/v4.3.3), lu le 22/12/2026 :

- ordre : `pkg/action/install.go` l.517-567 (hooks `pre-install`, création, attente, `post-install`) ; `pkg/action/upgrade.go` l.456-508 ; l.255-270 (mise à jour d'une release en échec) ;
- hooks non `Job` jugés prêts tout de suite : `pkg/kube/statuswait.go` l.78-100 ; suppression par défaut `before-hook-creation` : `pkg/action/hooks.go` l.237 ;
- `--wait`, `--atomic` : `pkg/cmd/flags.go` l.59-120, `pkg/cmd/install.go` l.190-199 ; réutilisation des valeurs : `pkg/action/upgrade.go`, `reuseValues` ;
- dépendances : `pkg/chart/v2/util/dependencies.go`, `processDependencyEnabled` ; `pkg/downloader/manager.go` l.280 ; schémas : `pkg/chart/common/util/jsonschema.go` l.77.

Documentation :

- [Helm, hooks](https://helm.sh/docs/topics/charts_hooks/) : poids, hooks des sous-charts évalués, ressources de hook non gérées avec la release ;
- [HIP-0025](https://helm.sh/community/hips/hip-0025) : `status: draft` ; PR [32923](https://github.com/helm/helm/pull/32923), [32924](https://github.com/helm/helm/pull/32924), [32925](https://github.com/helm/helm/pull/32925) ouvertes ;
- Kubernetes : [Secret requis](https://kubernetes.io/docs/concepts/configuration/secret/#restriction-secret-must-exist), [reprises d'un Job](https://kubernetes.io/docs/concepts/workloads/controllers/job/#pod-backoff-failure-policy) (10 s, 20 s, 40 s…), [`imagePullSecrets` d'un ServiceAccount](https://kubernetes.io/docs/tasks/configure-pod-container/configure-service-account/#add-imagepullsecrets-to-a-service-account) ;
- [ASP.NET Core, health checks](https://learn.microsoft.com/aspnet/core/host-and-deploy/health-checks) : `CanConnectAsync`.

Essais :

- 22/12/2026, sans cluster : `helm template` et `helm lint` 4.2.2 sur une copie des deux charts, avec un parapluie jetable ;
- 22 et 23/12/2026, Helm 4.3.3 sur un cluster Minikube jetable (Kubernetes v1.37.0, driver docker, 4 CPU, 6 144 Mio puis 3 072), images de Catalog et d'Order construites depuis leurs branches. Un namespace neuf par ligne du tableau. Les durées sont celles de la commande, images déjà dans le nœud ;
- 23/12/2026, le script et les charts de GF-65, sur un cluster du même genre : mots de passe affichés, installation coupée, `--reset-values`.

## Limites

- À la mise à jour, l'ordre est vu, pas l'effet d'une colonne qui manquerait : la migration essayée ne changeait aucun schéma.
- L'appel d'Order à Catalog n'est pas vu : il demande un jeton de Keycloak. Seule l'adresse a répondu, depuis un autre pod.
- Tout a tourné sous Linux. Ni la CD, ni Windows, ni le temps de téléchargement des images ne sont essayés.

## Pourra resservir pour

GF-65, GF-67 (Secrets, accès à GHCR), GF-68 (valeurs de démonstration), GF-72 (bases), GF-78.
