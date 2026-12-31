# CI/CD GoodFood

Chaîne CI/CD du POC, conforme au [cadrage](cadrage-poc.md), aux
[exigences de qualité](qualite-exploitation.md), à la
[stratégie de tests](test-strategy.md) et aux règles de
[pilotage du projet](pilotage-soutenance.md).
Solution principale : **GitHub Actions**. La seconde, Jenkins, est décrite [plus bas](#seconde-solution-cicd--jenkins).

## Workflows

| Fichier | Déclencheurs | Rôle |
|---|---|---|
| `.github/workflows/ci.yml` | push `dev` et `main`, PR, manuel | Détecte les modules du monorepo selon son [organisation](architecture-technique.md#7-organisation-du-repository), par fichier de build et non par nom, puis exécute `build`, `test` et `lint` par stack (Maven/Gradle, .NET, Node, Python). Un module .NET (`*.sln`, `*.slnx` ou `*.csproj`) doit avoir un `global.json` : la CI installe le SDK qui y est déclaré. Un module Node (`package.json`) doit avoir un `.nvmrc`, qui donne sa version de Node. Contrôle aussi les charts, et rejoue les cas d'essai des alertes de la [supervision](../infra/monitoring/README.md). Écrit le résultat des tests de chaque module dans le résumé du run : le total, puis le nom et le message de chaque test en échec. Les rapports complets y sont joints, gardés 90 jours ([recherche](recherches/github-actions-test-report.md)). Job final **`ci-gate`** = check unique à exiger. |
| `.github/workflows/security.yml` | push `dev` et `main`, PR, manuel, hebdo | **`secrets`** : Gitleaks lit à chaque PR et à chaque push tout l'historique, commits de la PR compris, et le lundi ou à la main celui de toutes les branches, avec la même image que Jenkins ([recherche](recherches/ci-scanner-actions.md#suite-du-27122026--gitleaks-sans-son-action)). **`dependencies`** : `dotnet restore --use-lock-file` dans chaque module .NET, pour écrire les `packages.lock.json` que Trivy lit (il ne lit pas un `.csproj`), et `mvn dependency:resolve` sur chaque `pom.xml`, pour télécharger les paquets Java que Trivy cherche (il saute sans erreur ceux qu'il n'obtient pas), puis Trivy fs (vuln + secrets + misconfig, échec sur CRITICAL/HIGH), puis le rapport complet (toutes sévérités) dans le résumé du job, sans bloquer. Ni `dependency-review` ni envoi au code scanning : les deux demandent GitHub Code Security sur un dépôt privé, et Trivy bloque déjà les mêmes failles ([recherche](recherches/ci-scanner-actions.md)). |
| `.github/workflows/sonar.yml` | appelé par `ci.yml` après les tests, pour `dev` et les PR qui la visent | Compile d'abord les modules Maven (`mvn compile`), car Sonar lit leurs classes compilées. Puis analyse SonarQube/SonarCloud Java, Python et JS/TS (pas encore le C#, voir [sonar.md](sonar.md)), avec la couverture des tests Java, Python et TypeScript du même run, **Quality Gate bloquant** (`sonar.qualitygate.wait=true`). Auto-skip tant que `SONAR_TOKEN` est absent. |
| `.github/workflows/cd.yml` | push `dev` et `main`, tags `v*`, manuel | **`images`** : build + push GHCR par service ayant un `Dockerfile`, puis scan Trivy de l'image. Étiquettes : la branche (`dev`, `main`), le commit, la version du tag ; `latest` ne suit que `main`. Les images `dev` servent à la recette ([livret Scrum](livret-scrum.md), D-11). **`deploy-minikube`** : Minikube jetable, démarré puis rempli par les deux scripts des postes ([`infra/minikube/`](../infra/minikube/README.md)), avec les ressources du runner : les bases, RabbitMQ et Redis, puis tous les services, avec les images de ce commit. Un seul pod qui ne démarre pas, ou un service qui ne lit pas sa file RabbitMQ, fait échouer le job. Il joue ensuite la petite charge du [test de charge](../tests/performance/README.md) : une seule requête en échec, ou une commande payée plusieurs fois ou pas du tout, le fait échouer. Le rapport est joint au run, gardé 90 jours. Il ouvre alors GoodFood et joue le [test de parcours complet](../tests/end-to-end/README.md), de la connexion à la remise du repas : une seule étape ratée le fait échouer. Il joue ensuite les [pannes provoquées](../tests/resilience/README.md) : Order, la Saga, RabbitMQ, la gateway et Keycloak tombent l'un après l'autre. Une commande perdue, doublée ou pas payée, un service qui ne revient pas, ou une porte ouverte en plus de la gateway, fait échouer le job. Il commande alors [par les écrans du site](../tests/end-to-end/README.md#le-parcours-par-les-écrans), sur les moteurs de Chrome et de Safari : une page cassée, une faute d'accessibilité ou une erreur dans la console du navigateur le fait échouer. Puis il installe la [supervision](../infra/monitoring/README.md) : un service dont Prometheus ne lit pas les mesures fait échouer le job. Il affiche enfin les pods et le CPU qu'ils demandent. **`courier-app`** : construit l'appli Android du livreur et la garde 90 jours, prête à [installer sur un téléphone](../apps/courier-mobile/README.md#installer-lappli-sans-la-construire). Aucun autre job ne l'attend. |
| `.github/workflows/verify-actions-lockfile.yml` | push `dev` et `main`, PR | **`actions-lockfile`** : vérifie avec l'action officielle de l'extension `gh actions-lock` (`--verify`) que le fichier de verrouillage `actions.lock` est complet, à jour, et que ses entrées viennent bien de leur source (risque DEV-3 de la [stratégie de tests](test-strategy.md)). À part des autres workflows, pour tourner même quand GitHub en refuse un qui ne correspond plus au fichier. |
| `.github/workflows/courier-phone.yml` | PR de Dependabot qui monte Capacitor, manuel | **`courier-phone`** : installe GoodFood dans un Minikube jetable, construit l'appli du livreur, puis livre deux commandes avec elle sur un téléphone simulé ([le parcours](../tests/end-to-end/README.md#le-parcours-dans-lappli-du-livreur)). Pas un contrôle obligatoire : sur les autres PR il ne se lance pas, et GitHub l'attendrait sans fin (décision D-61 du [livret Scrum](livret-scrum.md)). |
| `.github/workflows/demo-failure.yml` | manuel (choix du scénario) | Scénario d'échec pour la [soutenance](pilotage-soutenance.md#5-préparation-de-la-soutenance) : test rouge, Quality Gate, dépendance vulnérable, secret détecté, rollout échoué. |
| `.github/dependabot.yml` | planifié | Mises à jour de dépendances : github-actions, docker (dont les [images prises toutes faites](#images-prises-toutes-faites)), maven, nuget, npm. Une nouvelle version n'est proposée qu'après un délai, réglé dans le fichier (`cooldown`) ; les mises à jour de sécurité n'attendent pas, mais Dependabot n'en fait pas pour les images Docker. |

Sonar (un projet par module, branche principale `dev`, outil d'analyse par langage, extension dans l'IDE) : voir [sonar.md](sonar.md).

Charts Helm : le job `charts` de `ci.yml`, que `ci-gate` exige aussi, les contrôle avec `helm lint --strict`, puis les remplit avec `helm template`. Seule cette seconde commande échoue quand une valeur obligatoire manque : `helm lint` ne fait qu'avertir, et Trivy saute alors les charts des services sans passer au rouge.

Mots de passe : ne jamais ajouter à la CD `--debug`, `--dry-run=server` ni `helm get manifest`, qui écriraient ceux des bases, de RabbitMQ et de Redis dans le journal du run.

### Scénario de réussite et scénario d'échec

- **Réussite** : ouvrir une PR → `ci-gate`, `secrets`, `dependencies` verts → merge autorisé.
- **Échec** : Actions → *Demo - failure scenarios* → *Run workflow* → choisir le scénario. Le run passe au rouge avec un message explicite.

## Configuration requise du dépôt

### 1. Secrets et variables (Settings → Secrets and variables → Actions)

| Nom | Type | Requis | Usage |
|---|---|---|---|
| `SONAR_TOKEN` | secret | pour la Quality Gate | Auth Sonar. Sans lui, `sonar.yml` se met en warning. |
| `SONAR_HOST_URL` | variable | si SonarQube auto-hébergé | Vide ⇒ SonarCloud. |
| `GITHUB_TOKEN` | fourni | — | Push GHCR, téléchargement de nos images par le Minikube de la CD, commentaires PR (aucune action requise). |
| `ACTIONS_LOCK_TOKEN` | secret | oui | Jeton personnel « fine-grained » limité aux dépôts publics, sans aucune permission, créé sur le compte de Gabriel. Le job `actions-lockfile` s'en sert pour vérifier en ligne le fichier de verrouillage : le jeton du job ne suffit pas, car l'organisation `aquasecurity` filtre les adresses IP et GitHub lui refuse la lecture de `trivy-action` ([recherche](recherches/github-actions-supply-chain.md)). Sans lui, le job échoue. Le renouveler avant son expiration. Le créer aussi dans *Secrets and variables → Dependabot* : les PR de Dependabot ne voient pas les secrets Actions ([recherche](recherches/ci-scanner-actions.md)). |

Stripe / Mailjet : **non nécessaires en CI** (providers Mock). Les clés sont dans un Secret du cluster de chaque poste, jamais dans Git : [Les Secrets du cluster](../infra/minikube/README.md#les-secrets-du-cluster).

### 2. Permissions Actions

Settings → Actions → General :
- *Workflow permissions* : **Read repository contents and packages permissions** (les jobs élèvent `packages: write` localement quand ils poussent une image).
- Packages : le premier push crée `ghcr.io/<owner>/goodfood/<service>` ; le garder *Private* ([livret Scrum](livret-scrum.md), D-36).

Settings → Advanced Security :
- *Secret Protection* et *Push protection* : **activés** depuis le 26/12/2026. GitHub refuse un push qui contient un secret dont il reconnaît la forme (clé Stripe, jeton GitHub), et ouvre une alerte s'il en trouve un dans le dépôt. Il ne reconnaît pas une clé Mailjet, et le secret d'un webhook Stripe (`whsec_…`) ne donne qu'une alerte ([recherche](recherches/ci-scanner-actions.md#suite-du-26122026--ce-que-la-recherche-de-secrets-lit)).
- *Dependabot alerts* et *Dependabot security updates* : **activés** depuis le 13/12/2026. Les alertes signalent une faille publiée après la fusion, que Trivy ne verrait qu'au passage suivant ; les correctifs ouvrent une PR vers la branche par défaut (`dev`).
- *Dependency graph → Automatic dependency submission* : **activé** depuis le 23/12/2026, une fois le premier module dans `dev` : sans module, son contrôle échouait. Il envoie au graphe des dépendances celles qu'on ne voit qu'au build, mais seulement pour .NET : aucun passage pour Java n'est parti après la fusion de la gateway (#57, 23/12/2026), et nous n'en avons pas trouvé la cause. Pour Java, GitHub ne connaît donc que les 14 paquets écrits dans nos `pom.xml`, dont 9 sans version : ne pas compter sur ses alertes. Trivy, lui, lit tous ceux que la gateway livre ([recherche](recherches/ci-scanner-actions.md)).

### 3. Protection de `dev` et `main`

Le rôle de chaque branche (`dev`, recette, passage dans `main`) est décrit dans [pilotage-soutenance.md](pilotage-soutenance.md) §3.

**GitHub applique ces rulesets depuis le 25/12/2026**, jour où le dépôt est devenu public : sur un dépôt privé, l'offre GitHub Free ne les applique pas ([recherche](recherches/github-free-branch-protection.md)). Une PR ne se fusionne donc plus avec un contrôle rouge. Personne ne peut passer outre, admins compris : la liste de contournement (*Bypass list*) est vide.

Pour les recréer, importer les trois fichiers, un à la fois : Settings → Rules → Rulesets → *New ruleset* → *Import a ruleset*.

| Fichier | Cible | Ce qu'il exige |
|---|---|---|
| `.github/rulesets/dev-branch-ruleset.json` | `dev` | Une PR, fusionnée en squash (historique linéaire), fils de discussion résolus. Contrôles `ci-gate`, `jira-key`, `secrets`, `dependencies`, `sonar / sonar` et `actions-lockfile`, sur une branche à jour : si `dev` a avancé, cliquer sur *Update branch* dans la PR. Ni suppression ni force-push. Aucune approbation ni signature exigée. |
| `.github/rulesets/main-branch-ruleset.json` | `main` | Les règles de `dev`, plus deux : l'approbation d'un autre membre, qui n'a pas fait le dernier push (un nouveau push l'annule), et des commits signés. Trois différences : fusion par commit de fusion, pour garder sur `main` les commits des stories et leurs auteurs ([recherche](recherches/github-merge-methods.md)) ; pas de `sonar`, que `sonar.yml` ne lance que pour `dev` ; branche à jour non exigée, car après un commit de fusion, `main` a un commit que `dev` n'a pas. |
| `.github/rulesets/version-tag-ruleset.json` | tags `v*` | Un tag de version ne se déplace pas et ne se supprime pas : `cd.yml` publie les images à partir de lui. |

Sur `main`, `jira-key` demande une clé `GF-` dans le titre de la PR `dev` → `main`, puisque sa branche n'en a pas. Les commits signés n'y demandent aucun réglage sur les postes : `main` ne reçoit que des commits de `dev`, et GitHub signe lui-même ceux qu'il crée en fusionnant (vu le 25/12 sur les 50 commits de `dev` absents de `main`).

Un ruleset se change à deux endroits : sur GitHub, qui l'applique, et dans son fichier. Ils disent la même chose, sauf pour la revue `CODEOWNERS` de `main` : le fichier la demande, GitHub ne l'a pas gardée à l'import du 20/12. Sans effet ici, car `CODEOWNERS` nomme les trois membres : l'approbation de n'importe lequel suffit dans les deux cas. Autre écart, sans effet lui aussi : GitHub n'accepte `actions-lockfile` que s'il vient de GitHub Actions.

Settings → General, réglages que GitHub applique :
- *Default branch* : `dev` ;
- *Pull Requests* : cocher **Allow merge commits** et **Allow squash merging**, décocher **Allow rebase merging** ; cocher **Automatically delete head branches**. Elle ne supprime pas `dev` après la PR `dev` → `main` : GitHub demande de choisir une autre branche par défaut avant de supprimer celle-ci.

### 4. CODEOWNERS

`.github/CODEOWNERS` nomme les trois membres comme relecteurs de tout le dépôt. Depuis que le dépôt est public, GitHub leur demande une relecture à chaque PR ouverte, Dependabot compris (vu le 25/12 sur #70). Vers `dev`, cette demande ne bloque pas la fusion ; vers `main`, il faut une approbation (§3).

### 5. Accès au dépôt public

Seuls les trois membres peuvent écrire. Toute autre personne peut lire et copier le dépôt, rien de plus. Les réglages qui le garantissent :

| Réglage | Où | Valeur |
|---|---|---|
| Accès en écriture | Settings → Collaborators and teams | Les trois membres, personne d'autre |
| Qui peut ouvrir une PR | Settings → General → *Features* → *Pull requests* | Collaborateurs seulement |
| Issues et commentaires | Settings → Moderation options → *Interaction limits* | Collaborateurs seulement, **jusqu'au 25/06/2027** : GitHub limite ce réglage à six mois, à refaire ensuite |
| Contrôles lancés par une PR venue d'une copie | Settings → Actions → General | Accord d'un membre pour toute personne extérieure |

Les journaux des workflows sont publics eux aussi : ne jamais y afficher un secret, même tiré au hasard pour un essai. Les images Docker restent privées (D-36) : la visibilité d'un paquet ne suit pas celle du dépôt.

## Ajout d'un service dans la chaîne

Aucune modification des workflows n'est nécessaire, sauf pour un Secret dont la valeur vient de GitHub (« Ajouter un service au cluster », étape 4). Il suffit que le dossier du service contienne :

- un fichier de build reconnu : `pom.xml`, `build.gradle*`, `*.csproj`/`*.sln`/`*.slnx`, `package.json` ou `pyproject.toml` ;
- pour un module Python : `uv.lock` et `.python-version`, avec `pytest`, `pytest-cov` et `ruff` dans le groupe de dépendances `dev`. La CI utilise [uv](https://docs.astral.sh/uv/) et échoue si `uv.lock` n'est plus à jour, si aucun test n'est trouvé, ou si une dépendance n'existe pas déjà compilée (_wheel_) ;
- un `Dockerfile` (pour être livré par `cd.yml`). S'il installe les correctifs de son image de base (`apk upgrade`), nommer son étape finale `runtime` : `cd.yml` refait l'étape de ce nom à chaque build, sinon les anciens correctifs resteraient dans le cache. Le build ne voit que le dossier du module, et, sous le nom `apis`, celui des contrats : un module qui en lit un le copie avec `COPY --from=apis` (exemple : celui du [site client](../apps/customer-web/Dockerfile)) ;
- des tests produisant du JUnit XML / TRX.

Vérifier la détection en local : `bash .github/scripts/detect-modules.sh` (nécessite `jq` + Git Bash sous Windows).

Couverture dans Sonar : celle des modules Maven, Python et Node est branchée. `ci.yml` la mesure pendant les tests et `sonar.yml` l'envoie. Le module Maven doit avoir dans son `pom.xml` le plugin JaCoCo, qui écrit le rapport (exemple : celui de la [gateway](../gateway/spring-cloud-gateway/pom.xml)) ; le module Python dit quoi mesurer dans `[tool.coverage.run]` de son `pyproject.toml` ; le module Node, dans son `vite.config.ts` (exemple : celui du [site client](../apps/customer-web/vite.config.ts)). Pour un autre langage, écrire le rapport dans un dossier que `ci.yml` publie déjà, et décommenter sa ligne dans `sonar-project.properties`.

### Ajouter un service au cluster

1. **Son chart**, dans `infra/helm/charts/<service>/` : partir d'une copie de celui d'un service déjà installé. Helm l'installe sans autre réglage. Le dossier du module, celui du chart et le `name:` de `Chart.yaml` portent le même nom : sinon, Helm ignore sans le dire l'image que le script lui donne. Le chart lit cette image dans `image.repository`, `image.tag` et `image.pullPolicy`. Le `Job` qui migre la base est un hook `pre-install,pre-upgrade` : Helm attend qu'il ait réussi avant de changer les pods. Garder les annotations `prometheus.io/*` du `Deployment`, avec le port et le chemin des mesures du service : sans elles, la CD échoue à l'étape qui installe la [supervision](../infra/monitoring/README.md#si-un-service-nest-pas-lu). Elles ne sont pas demandées à un module d'`apps/`, qui ne publie pas de mesures.
2. **Une base PostgreSQL ?** Une ligne dans [`infra/data/values.yaml`](../infra/data/README.md#ajouter-une-base), par exemple `payment-db: payments` : le Secret et ses quatre clés sont créés avec elle. Le `Job` de migration garde au moins un nouvel essai (`backoffLimit`) : une base déclarée prête peut encore refuser la connexion pendant une seconde.
3. **Des messages ?** Une entrée au nom du service sous [`rabbitmq.accounts`](../infra/data/README.md#ajouter-un-compte), avec ses droits : son Secret, par exemple `payment-rabbitmq`, est créé avec elle. Le service y lit l'adresse de RabbitMQ, clé `uri`, par une variable `env` avec un `secretKeyRef` : c'est à cela que le contrôle final (étape 7) reconnaît un service qui se sert de RabbitMQ. Il ne verrait pas un Secret lu par `envFrom` ou monté en fichier. Le service crée ses files à son démarrage.
4. **Un autre Secret ?** Une ligne avec `create_secret` dans `infra/minikube/deploy-goodfood.sh`, que les postes et la CD exécutent, et une dans le tableau des [Secrets du cluster](../infra/minikube/README.md#les-secrets-du-cluster). Si une personne donne ses valeurs, ajouter aussi un appel à `require_provider_values`, qui refuse avant tout changement quand il en manque. Si sa valeur vient de GitHub, l'ajouter aussi sous `env:`, à l'étape « Deploy with Helm » de `cd.yml`.
5. **Son CPU dans la CD**, s'il demande plus de 25m : ses lignes dans `infra/helm/values-cd.yaml`, qui dit pourquoi.
6. **Un bonus ?** Le déclarer dans `infra/helm/Chart.yaml` avec une `condition`, pour pouvoir l'éteindre, comme Notification Service.
7. **L'essayer** avant de pousser : `bash infra/minikube/deploy-goodfood.sh --build <service>`. Le script refuse un service dont la CI ne reconnaît pas encore le fichier de build. À la fin, il vérifie lui-même que chaque file du service a un lecteur : un service refusé par RabbitMQ peut quand même se dire prêt. Ce contrôle a deux limites. Une file que RabbitMQ a refusé de créer ne se voit pas si le service en a une autre qui a son lecteur. Et un service qui ne ferait que publier n'aurait pas de file : le contrôle échouerait pour rien (il n'y en a aucun aujourd'hui).

## Seconde solution CI/CD : Jenkins

La consigne écrite demande **deux solutions CI/CD**, comparées avec leurs avantages et leurs inconvénients. GitHub Actions est la principale ; la seconde est **Jenkins** ([livret Scrum](livret-scrum.md), D-08).

- **Où il tourne** : sur un poste Linux de l'équipe, hors de Minikube, dont il prendrait la mémoire. Les autres membres n'ont pas à l'installer. Le démarrer, lire un build, l'arrêter : [`infra/jenkins/`](../infra/jenkins/README.md).
- **Ce qu'il fait** : les mêmes étapes que GitHub Actions, décrites dans un `Jenkinsfile` : détection des modules, Gitleaks, Trivy, puis, pour les modules .NET seulement, construction, tests et images. Il ne publie et ne déploie rien. L'analyse Sonar, le contrôle des charts, celui des workflows et celui des failles dans les bibliothèques Java restent à GitHub Actions.
- **Ce que les deux partagent**, sinon la comparaison ne prouverait rien : la détection des modules (`.github/scripts/detect-modules.sh`), la construction et les tests (`.github/scripts/build-and-test.sh`), l'image de Gitleaks ([`infra/jenkins/Dockerfile`](../infra/jenkins/Dockerfile)), et ce qui fait échouer un scan Trivy (`.github/trivy-blocking.yaml`). L'appel de Trivy reste propre à chacune : sa version dans Jenkins se change avec son action ([livret Scrum](livret-scrum.md), DL-28).

### La comparaison

**GitHub Actions reste notre solution principale** : elle construit tous les modules, bloque une PR rouge et ne demande aucun serveur. **Jenkins** répond plus vite, sur le poste et sans réseau, et montre mieux un test en échec ; en échange, l'équipe entretient et protège un serveur.

Mesuré le 25/12/2026 sur le même travail des deux côtés : Gitleaks, Trivy, construction, 219 tests et images de Catalog et d'Order. Médianes ; chaque valeur est dans la [recherche](recherches/ci-cd-solutions-comparison.md#les-mesures-du-25122026).

| Mesure | GitHub Actions | Jenkins |
|---|---|---|
| Attente avant le départ | 7 s | 30 s : il regarde le dépôt chaque minute |
| Durée | 117 s, sur des machines neuves à chaque fois | 91 s sans cache, 41 s avec |
| Résultat | 219 tests réussis, aucun constat | Le même |
| Trouver un test en échec, depuis la page du passage | [La page](captures/ci-cd/github-red-run.png) dit quel service a échoué. Le nom et la ligne ne sont que dans le journal du job. Depuis GF-97, le nom et le message sont aussi sur la page | Le nom est [sur la page](captures/ci-cd/jenkins-red-build.png), la ligne [un clic plus loin](captures/ci-cd/jenkins-failed-test.png) |
| Secrets à créer pour ce travail | Aucun depuis GF-107. Le jour de la mesure, un : la licence de `gitleaks-action` | Aucun |
| Ce que ça prend | Rien sur le poste | Jusqu'à 4,5 Gio de mémoire, et environ 7 Go de disque |

Les machines diffèrent (4 CPU chez GitHub, 20 sur notre poste) : ces durées disent ce que nous attendons, pas quel outil est le plus rapide.

| | GitHub Actions | Jenkins |
|---|---|---|
| **Avantages** | Aucun serveur à tenir. Une machine neuve à chaque passage. Le verdict est sur la PR, vu de toute l'équipe, et une PR rouge ne se fusionne pas (§3). Tous nos langages, Sonar et le déploiement | Marche sans réseau et sans compte (essayé, réseau de Docker coupé). Construit un commit avant tout push, et l'image avant la fusion. Les caches restent d'un build à l'autre. Un échec se lit en un clic |
| **Inconvénients** | Rien ne se lance sans réseau. L'image n'est construite qu'après la fusion dans `dev` | Un serveur à installer, à mettre à jour et à protéger : 75 greffons et Trivy se montent à la main. Rien n'apparaît sur la PR. Le poste doit être allumé |
| **Limites** | Dépend des conditions de GitHub : le 24/12, le crédit gratuit d'un dépôt privé était épuisé, et plus aucun contrôle ne s'est lancé jusqu'au passage du dépôt en public ([recherche](recherches/github-actions-credit.md)) | Modules .NET seulement. Ne publie et ne déploie rien. Tant qu'il est allumé, un paquet piégé peut atteindre le compte de la personne ([livret](livret-scrum.md), DL-27). Linux seulement, par choix (D-08) |

**Quand choisir l'un ou l'autre** : GitHub Actions pour une équipe dont le code est déjà sur GitHub. Jenkins quand le code ou les machines ne peuvent pas sortir de l'entreprise, ou quand un service en ligne ne suffit pas, à condition que quelqu'un s'en occupe.

Le protocole et les solutions écartées sont dans la [recherche](recherches/ci-cd-solutions-comparison.md).

## Références d'actions à surveiller

`aquasecurity/trivy-action@v0.36.0` (avec le `v` : les tags sans `v` ont été supprimés après l'attaque de mars 2026, voir [recherche](recherches/ci-scanner-actions.md)), `SonarSource/sonarqube-scan-action` (jamais la v5 : faille d'injection par `args`, GHSA-5xq9-5g24-4g6f). Chaque action est figée sur un commit par le fichier de verrouillage `.github/workflows/actions.lock`, qui donne aussi sa version. Dependabot `github-actions` le met à jour avec les montées.

## Images prises toutes faites

PostgreSQL, MongoDB, RabbitMQ, Redis, Keycloak, Prometheus et Grafana viennent de leur éditeur. Dependabot propose leurs nouvelles versions, mais aucun contrôle ne cherche leurs failles ([livret](livret-scrum.md), DL-54).

**Une de ces PR peut être verte sans que l'image ait démarré** : la CI n'essaie que Keycloak (test de connexion de la gateway) et `promtool`, l'outil de contrôle de Prometheus. Avant de la fusionner, lancer la CD sur sa branche, qui installe tout dans un Minikube neuf :

```bash
gh workflow run cd.yml --ref <branche de la PR>
```

À regarder en plus, selon l'image :

- **PostgreSQL, MongoDB, RabbitMQ** : les notes de version. La CD part de bases vides, elle ne prouve pas que la nouvelle version relit les données d'un poste.
- **Keycloak** : la date de publication. Dependabot propose ses versions sans attendre 14 jours, car il ne lit pas les dates de `quay.io` ([recherche](recherches/ci-scanner-actions.md#suite-du-27122026--les-images-prises-toutes-faites)).
- **Redis** : rien de plus. Il repart vide à chaque démarrage.
- **Grafana** : sur son poste, depuis la branche de la PR, relancer `bash infra/monitoring/install-monitoring.sh`, puis [ouvrir le tableau de bord](../infra/monitoring/README.md#ouvrir-grafana). Aucun contrôle ne regarde s'il s'affiche.
