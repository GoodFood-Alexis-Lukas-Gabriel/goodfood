# Seconde solution CI/CD : options et protocole de comparaison

Une note est une proposition, pas une décision (voir `README.md`). L'équipe a retenu Jenkins le 22/12/2026 : D-08 du [livret Scrum](../livret-scrum.md).

## Question

22/12/2026, ticket GF-69 : quelle seconde solution CI/CD expérimenter à côté de GitHub Actions, et comment la comparer, avec une soutenance le 8 janvier 2027 et une seule personne sur le sujet ?

Ce qui est noté :

- Grille, 3 points : « 2 plateformes CI/CD sont expérimentées. Leur démonstration met en avant les avantages et inconvénients de chacune d'elles ».
- Consigne, §2 : « Vous devez sélectionner et comparer deux solutions CI/CD (ex. GitHub Actions vs GitLab CI, Jenkins vs ArgoCD…). Vous démontrez leur fonctionnement à travers une démonstration technique. Les forces, faiblesses et limites de chaque solution doivent être présentées. »
- [Stratégie de tests](../test-strategy.md), §8 : la seconde solution « lance les mêmes tests de l'étage PR » ; la comparaison porte sur la durée, le résultat identique et la lisibilité d'un échec.

## Réponse

**Proposition : Jenkins sur le poste, dans un conteneur, avec un second conteneur `docker:dind` (un démon Docker à part) pour les tests et les images.** Essayé le 22/12/2026 sur Order, de la détection au scan de l'image : 125 tests passés, 0 sauté ([l'essai](#lessai-du-22122026)). Repli : GitLab CI sur gitlab.com avec un runner à nous.

| Option | Exécute les mêmes tests | Coût et compte | Mémoire sur le poste | Sans réseau | Ce qu'on peut montrer face à GitHub Actions | Travail |
|---|---|---|---|---|---|---|
| Jenkins local | Oui (essayé) | Gratuit, aucun compte | Jenkins 0,8 Gio au pic ; tests, images et scans jusqu'à 3 Gio | Oui, caches remplis (essayé le 23/12/2026, réseau de Docker coupé) | Le plus : serveur à soi contre service en ligne | Moyen à élevé |
| GitLab CI, machines de GitLab | Oui | 400 minutes par mois, carte bancaire possible | Nulle | Non | Moyen : deux services en ligne, YAML proche | Faible à moyen |
| GitLab CI, runner à nous | Oui | Gratuit, aucune minute comptée | Les tests | Non | Moyen, plus le déploiement sur notre cluster | Moyen |
| GitLab complet en local | Oui | Gratuit | 8 Go au moins, en plus de Minikube | Oui | Comme GitLab | Élevé, peu réaliste ici |
| Argo CD | **Non** | Gratuit | Dans Minikube (à mesurer) | Non, sauf dépôt Git dans le cluster | Fort, mais sur le déploiement seul | Moyen |
| Une seule solution validée | — | — | — | — | Rien à comparer | Très faible, 3 points en jeu |

## Ce que les deux solutions devront exécuter

Ce que font aujourd'hui les [workflows](../../.github/workflows/) :

1. détecter les modules (`.github/scripts/detect-modules.sh`) ;
2. construire et tester chaque module (`ci.yml`) ; pour les deux services .NET, les tests lancent PostgreSQL et RabbitMQ par Testcontainers, donc **il faut un Docker utilisable depuis le job** ;
3. Gitleaks (`security.yml`) ;
4. Trivy sur les fichiers, CRITICAL et HIGH bloquants (`security.yml`) ;
5. construire les images, les scanner avec Trivy (`cd.yml`) ;
6. déployer avec Helm (`cd.yml`).

À prévoir quelle que soit l'option :

- **Le code .NET n'est pas encore dans `dev`** (PR #31 à #37). Sur `dev`, `detect-modules.sh` ne reconnaît pas les `.slnx` : la version de ces branches l'ajoute, et `ci.yml` y prend le SDK dans `global.json` (.NET 10). L'expérience part de `dev` après leur fusion.
- **Des scripts communs** : sortir les commandes des étapes 2 à 6 dans des scripts que les deux solutions appellent. Sinon la même commande est écrite deux fois, et « résultat identique » ne prouve rien.
- **Les mêmes versions d'outils** : Gitleaks 8.24.3 (celle de l'action, voir [ci-scanner-actions](ci-scanner-actions.md)) et Trivy 0.70.0 (défaut de `trivy-action` v0.36.0). Les prendre par leur empreinte : des images Trivy ont été compromises en 2026 (voir la même note).
- **La même portée pour Gitleaks** : sur un push ou une PR, l'action ne lit qu'une plage de commits ; la commande seule lit tout l'historique.
- **Un pipeline qui ne trouve aucun module doit échouer.** Pendant l'essai de Jenkins, une liste de modules vide est passée inaperçue jusqu'à la lecture des résultats de tests.
- **Ne pas publier sur les étiquettes de GHCR** (`dev`, `main`, `sha-…`) : la seconde solution écraserait les images de recette. Images locales, ou un préfixe à part.
- **Sonar** : proposé hors comparaison. L'offre gratuite n'analyse que `dev` et les PR qui la visent (voir [sonar.md](../sonar.md)) ; un second analyseur brouillerait ce résultat. C'est un écart au « mêmes tests de l'étage PR » de la stratégie, à accepter par écrit.

## Option 1 : GitLab CI

### Ce qui serait montré

1. `git push gitlab dev` : le même commit part vers un projet privé de gitlab.com.
2. Un fichier `.gitlab-ci.yml` : étapes `detect`, `test`, `security`, `image`, `deploy`.
3. La détection génère la liste des jobs par un [pipeline enfant dynamique](https://docs.gitlab.com/ci/pipelines/downstream_pipelines/#dynamic-child-pipelines) (le résultat d'un job devient la configuration du suivant). Plus simple et moins fidèle : écrire les deux modules en dur.
4. Tests .NET avec le service `docker:dind` et `DOCKER_HOST=tcp://docker:2375`, comme le décrit [Testcontainers](https://github.com/testcontainers/testcontainers-dotnet/blob/develop/docs/cicd/index.md). Les machines de GitLab sont en mode `privileged` ([machines Linux](https://docs.gitlab.com/ci/runners/hosted_runners/linux/)).
5. Déploiement : seulement avec un runner sur le poste, qui peut atteindre Minikube. Une machine de GitLab ne le voit pas.

### Offre gratuite (lue le 22/12/2026)

- 400 minutes de calcul par mois et par groupe ([minutes](https://docs.gitlab.com/ci/pipelines/compute_minutes/)). Machine par défaut : 2 vCPU, 8 Go.
- Groupe privé : 5 utilisateurs au plus ([limite](https://docs.gitlab.com/user/free_user_limit/)).
- Carte bancaire : la [page des tarifs](https://about.gitlab.com/pricing/) dit qu'elle est demandée pour les machines partagées de gitlab.com. La [page de vérification d'identité](https://docs.gitlab.com/security/identity_verification/) dit que cela dépend d'un score de risque (e-mail, puis téléphone, puis carte, sans débit). **On ne sait pas ce qui sera demandé avant de créer le compte.**
- Runner à nous : « not affected by the compute quota » ([quota](https://docs.gitlab.com/ci/pipelines/instance_runner_compute_minutes/)) ; les tarifs ne demandent alors pas de carte.
- Miroir : de GitHub vers GitLab, **le miroir par tirage est payant** (Premium) ([tirage](https://docs.gitlab.com/user/project/repository/mirror/pull/)), comme « CI/CD for external repository » ([page](https://docs.gitlab.com/ci/ci_cd_for_external_repos/)). Le miroir par poussée est gratuit mais part de GitLab, pas de GitHub. Il reste le `git push` à la main. Un job GitHub Actions qui pousse vers GitLab marcherait aussi, mais ferait dépendre la seconde solution de la première.

### En local

- GitLab complet : 16 Go conseillés, 8 Go au minimum en configuration réduite ([exigences](https://docs.gitlab.com/install/requirements/)). Le poste a environ 10 Go libres avec Minikube : à écarter (`DÉDUIT`).
- Le runner seul : mémoire non lue dans la documentation (`INCONNU`, à mesurer). Il appelle GitLab, rien à ouvrir vers l'extérieur.

### Travail

1. Créer le compte et le projet privé, ajouter le second dépôt distant.
2. Écrire `.gitlab-ci.yml` sur les scripts communs.
3. Réussir les tests avec `docker:dind`.
4. Pour déployer : installer et enregistrer un runner, lui donner un accès limité au cluster.

**Jour J, ce qui peut casser** : réseau, file d'attente des machines gratuites (durée `INCONNU`), minutes épuisées, compte bloqué par la vérification. `docker:dind` sur un runner local avec Docker rootless : `NON VÉRIFIÉ`.

### Sécurité

- Le code des trois membres est copié chez un second hébergeur : demander leur accord avant.
- Secrets dans les variables CI/CD du projet GitLab. Jeton de poussée limité à ce projet.
- Runner sur le poste : quiconque peut pousser sur le projet exécute des commandes sur la machine. Préférer l'exécuteur `docker`. Monter la socket Docker donne le contrôle de Docker au job ([problèmes connus](https://docs.gitlab.com/ci/docker/using_docker_build/#known-issues-with-docker-socket-binding)).

### Face à GitHub Actions

- Forces : un seul fichier lisible, étapes et dépendances affichées en graphe, registre d'images intégré.
- Faiblesses : quota 400 minutes contre 12 $ inclus sur GitHub Free pour les dépôts privés d'une organisation, soit environ 2 000 minutes Linux (notre dépôt est public depuis le 25/12/2026 : ses minutes sont gratuites, [détail](github-actions-credit.md) ; `DÉDUIT` : 12 / 0,006 $, [facturation GitHub](https://docs.github.com/en/billing/concepts/product-billing/github-actions)) ; pas de catalogue d'actions équivalent, les commandes sont écrites à la main.
- Limites : notre dépôt reste sur GitHub ; sans miroir gratuit, les PR GitHub ne déclenchent rien.

## Option 2 : Jenkins

### Ce qui serait montré

1. Jenkins 2.580.3 (version LTS lue le 22/12/2026), image officielle prise par son empreinte, greffons figés, configuration dans un fichier ([Configuration as Code](https://www.jenkins.io/projects/jcasc/)) : aucun assistant à cliquer au premier démarrage.
2. Un `Jenkinsfile` dans le dépôt : mêmes étapes, sur la liste rendue par `detect-modules.sh`.
3. Tests .NET dans un conteneur du SDK, lancé par Jenkins : aucun SDK à installer sur le poste.
4. Gitleaks et Trivy lancés en conteneurs, par les scripts communs.
5. L'image construite puis scannée. Le déploiement n'a pas été essayé : les images sont dans le second démon, il faudrait les en sortir (`docker save`), les charger dans Minikube (`minikube image load`), puis lancer `helm upgrade` dans un namespace à part.
6. Un échec provoqué : la vue des étapes, le journal, « Restart from Stage » ([doc](https://www.jenkins.io/doc/book/pipeline/running-pipelines/)).

### L'essai du 22/12/2026

Lancé sur le poste Linux (Docker Engine 29.9.3 en mode rootless), avec une copie d'Order prise sur la branche de la PR #37. Rien n'est gardé dans le dépôt : GF-98 le fera.

| | Socket Docker du poste montée | Second conteneur `docker:dind` | `jenkins.war` sur le poste |
|---|---|---|---|
| Passe | oui, après trois réglages | oui, après un réglage (le dossier de cache) | non essayé |
| Tests d'Order | 125 passés, 0 sauté | 125 passés, 0 sauté | — |
| Durée, premier passage puis second | 52 s, puis 31 s | 71 s, puis 26 s | — |
| Mémoire au pic | Jenkins 927 Mio, construction des images 1 688, Trivy 1 024 | Jenkins 813 Mio, second démon 3 073 (son plafond, sans arrêt) | — |
| Propre à la machine | numéro de groupe et chemin de la socket, réseau du poste | rien | tout ce qui est à installer |
| À installer | Docker | Docker | Jenkins, Java, `jq`, les SDK de chaque langage, Gitleaks, Trivy |

- **Le second conteneur est retenu** : c'est la forme de la [documentation officielle](https://www.jenkins.io/doc/book/installing/docker/), et la seule des deux qui ne demande aucune valeur propre à la machine. Ses jobs ne voient pas les conteneurs du poste, dont Minikube (`DÉDUIT` : démon séparé) ; avec la socket montée, ils les voient (observé).
- Son prix : `--privileged`, un second cache d'images (2,8 Go), et des images invisibles de Minikube.
- Une durée par case, sur un seul poste : ces chiffres disent que ça tient, pas quel montage est le plus rapide.
- **Greffons** : 7 demandés, 75 installés avec leurs dépendances, tous figés.
- **Un test cassé** : son nom est sur la page du build (un clic), le message et la ligne en deux clics (greffon `mstest`, qui lit les `.trx`). **Un faux secret** : étape Gitleaks rouge ; le fichier, la ligne et le commit ne sont que dans le journal, la valeur y est masquée.
- Écarté d'abord : Jenkins dans Minikube, dont il prendrait la mémoire.

### Coût et mémoire

- Logiciel libre, aucun compte, aucune minute.
- Minimum : 256 Mo de mémoire ; conseillé pour une petite équipe : 4 Go ou plus ([prérequis](https://www.jenkins.io/doc/book/installing/linux/#prerequisites)).
- Mesuré le 22/12/2026 sur le poste Linux : 342 Mo au repos sans greffon, 471 Mio avec les 75 greffons ; au pic, le tableau ci-dessus. Plafonds de l'essai : 1,5 Gio pour Jenkins (tas Java de 768 Mo), 3 Gio pour le second démon. À côté de Minikube (6 Gio, 8 pour la démonstration), un poste de 16 Go ne tient pas les deux à la fois (`DÉDUIT` des plafonds).

### Accès au dépôt

- Soit un jeton GitHub « fine-grained » en lecture seule sur ce dépôt, avec une scrutation périodique (le poste n'a pas d'adresse publique, donc pas de webhook).
- Soit le clone local, sans jeton et sans réseau (essayé, dépôt monté en lecture seule). Le greffon Git le refuse par défaut ; il faut `hudson.plugins.git.GitSCM.ALLOW_LOCAL_CHECKOUT=true`, un risque nommé par son [README](https://github.com/jenkinsci/git-plugin#readme) (SECURITY-2478).

### Travail

1. Ranger dans le dépôt l'image, la liste des greffons et la configuration, avec leurs versions figées.
2. Sortir les commandes de la CI dans des scripts communs, puis écrire le `Jenkinsfile` dessus.
3. Donner une commande pour démarrer et une pour arrêter.
4. Si Jenkins déploie : sortir les images du second démon, et donner au job un `kubeconfig` limité à un namespace.

**Jour J, ce qui peut casser** : mémoire avec Minikube, Jenkins pas démarré, cache Maven/NuGet ou base de vulnérabilités de Trivy vide sans réseau.

**Un casque éteint peut faire échouer les tests** (vu le 23/12/2026, corrigé) : Ryuk, le conteneur de ménage de Testcontainers, démarre par défaut avec tous les droits ([réglage `TESTCONTAINERS_RYUK_CONTAINER_PRIVILEGED`, `true` par défaut](https://github.com/testcontainers/testcontainers-dotnet/blob/4.17.0/docs/custom_configuration/index.md)), donc avec chaque périphérique du PC. Avec un Docker rootless, un périphérique débranché après le démarrage du second Docker reste dans sa liste mais ne peut plus être monté : Ryuk ne démarre plus, et les tests qui ont besoin d'une base échouent. Reproduit sans matériel, avec un faux périphérique. `infra/jenkins/compose.yaml` met ce réglage à `false` : Ryuk n'a besoin que de la socket de Docker. Avec Docker Desktop : `INCONNU`, pas essayé.

### Sécurité

- Le second démon tourne en `--privileged`, qui « gives all capabilities to the container » ([Docker](https://docs.docker.com/engine/containers/run/)). Avec un Docker rootless, il reste borné aux droits du compte (`DÉDUIT`) ; avec Docker Desktop, `NON VÉRIFIÉ`.
- Un job peut lire les fichiers de Jenkins : la [doc](https://www.jenkins.io/doc/book/security/controller-isolation/) déconseille de construire sur le nœud intégré (le serveur lui-même). **Limite à accepter par écrit** : démonstration locale, écoute sur `127.0.0.1` et accès anonyme refusé (essayés), seules nos branches construites.
- Secrets dans le coffre de Jenkins (`Credentials`), jamais dans le `Jenkinsfile`.

### Face à GitHub Actions

- Forces : tout reste chez nous ; aucun quota ; marche sans réseau ; déploie sur notre cluster ; le modèle « serveur à soi » est très différent, donc la comparaison est parlante.
- Faiblesses : serveur et greffons à installer et mettre à jour ; syntaxe Groovy ; le résultat ne s'affiche pas sur la PR sans réglage de plus.
- Limites : disponible seulement quand le poste est allumé ; à relancer sur chaque poste qui veut s'en servir.

## Option 3 : Argo CD

- Argo CD se définit comme « a declarative, GitOps continuous delivery tool for Kubernetes » ([documentation](https://argo-cd.readthedocs.io/en/stable/)). Il ne construit pas et ne teste pas.
- **Couvre-t-il la grille ?** La consigne cite « Jenkins vs ArgoCD » en exemple de « deux solutions CI/CD » : il est donc admis comme solution. Mais avec GitHub Actions en face, on comparerait un outil de CI/CD à un outil de déploiement seul, et l'engagement « lance les mêmes tests » de la stratégie de tests ne tiendrait pas.
- Ce qu'on montrerait : GitHub Actions construit et teste ; Argo CD, dans Minikube, tire le chart depuis Git et l'applique. Contre `cd.yml` qui pousse vers un cluster jetable.
- Points à traiter :
  - Il lit Git toutes les 3 minutes environ par défaut ([synchronisation](https://argo-cd.readthedocs.io/en/stable/user-guide/auto_sync/)) ; prévoir un « Sync » à la main.
  - Nos charts visent l'étiquette `dev` : une nouvelle image sous la même étiquette ne change rien dans Git, donc rien n'est redéployé (`DÉDUIT` du principe GitOps). Il faudrait écrire l'étiquette `sha-…` dans Git.
  - Il rend les charts avec `helm template`, pas `helm install` ; les hooks `pre-install` et `pre-upgrade` de nos Jobs de migration deviennent `PreSync` ([Helm dans Argo CD](https://argo-cd.readthedocs.io/en/stable/user-guide/helm/)). À essayer.
  - Mémoire : le manifeste d'installation ne demande aucune ressource (`INCONNU`) ; il existe une installation réduite, « core ».
- Sécurité : droits d'écriture sur le cluster, et un accès en lecture au dépôt privé rangé dans un Secret du cluster.
- Intérêt à part : une bonne « évolution possible » à citer à l'oral.

## Option 4 : une seule solution, avec la validation écrite de l'intervenant

- Prévue par GF-69 et le [cadrage](../cadrage-poc.md). La consigne et la grille ne la prévoient pas.
- Coût : la ligne vaut 3 points sur 20. Sans accord, on risque de les perdre ; avec accord, on ne sait pas comment ils sont notés (`INCONNU`). La consigne veut aussi « au moins 10 minutes » de démonstrations.
- À garder seulement si l'intervenant répond par écrit avant le début du travail.

## Autres pistes regardées

- [`act`](https://nektosact.com/not_supported.html) (rejoue nos workflows GitHub en local) : mêmes fichiers, ce n'est pas une seconde plateforme ; plusieurs fonctions ignorées (`concurrency`, `permissions`, résumé du job).
- [Dagger](https://dagger.io/blog/) : un moteur que l'on écrit en code et que l'on lance depuis une CI ; sa 1.0.0 date du 21/12/2026 ([versions](https://github.com/dagger/dagger/releases)). Trop neuf, et un troisième sujet à expliquer.
- [Woodpecker](https://woodpecker-ci.org/docs/administration/configuration/forges/github) : léger, mais demande une application OAuth GitHub et une adresse où revenir ; les déclenchements par webhook supposent que GitHub atteigne le poste (`DÉDUIT`).
- Tekton : la CI écrite en objets Kubernetes ; prend de la mémoire dans le cluster du POC et ajoute beaucoup à expliquer (`DÉDUIT`, non étudié en détail).

## Protocole de comparaison

**Même entrée** : un commit de `dev` noté par son SHA, avec les modules .NET ; les mêmes scripts ; les mêmes versions d'outils. Périmètre : étapes 1 à 5 ci-dessus. Le déploiement se compare à part, les cibles étant différentes.

| Mesure | Comment la relever | Combien de fois |
|---|---|---|
| Attente avant le départ | Heure de déclenchement moins heure de début du premier job (API ou journal) | 3 |
| Durée totale à froid | Caches vidés ; début du premier job à fin du dernier | 3 |
| Durée au second passage | Relance du même commit, caches gardés | 3 |
| Durée par étape | Horodatages de chaque étape | Sur les mêmes runs |
| Résultat identique | Nombre de tests passés, échoués, sautés ; liste des constats Gitleaks et Trivy | Chaque run |
| Lignes de configuration | Lignes non vides et hors commentaires des fichiers propres à la solution, scripts communs exclus | 1 |
| Lisibilité d'un échec | Un test rouge provoqué sur une branche : nombre de clics et temps jusqu'au nom du test et à la ligne ; puis un faux secret | 1 par solution, par la même personne |
| Secrets | Liste : nom, endroit, droits | 1 |
| Coût | Minutes consommées, mémoire au pic (`free`, `docker stats`), temps de mise en place noté au fil de l'eau | 1 relevé |

On garde la médiane et les trois valeurs.

**Ce que la mesure ne prouve pas** : les machines diffèrent (4 CPU chez GitHub depuis que le dépôt est public, 20 sur le poste), donc une durée ne classe pas les outils ; trois essais ne donnent pas une statistique ; un seul petit dépôt ne dit rien à grande échelle ; la personne qui mesure connaît déjà mieux GitHub Actions.

**Preuves à garder** : pour chaque solution, la vue d'un run vert, la vue et le journal du run rouge, le relevé des durées (export texte), la page des secrets sans les valeurs, les deux fichiers de pipeline au commit mesuré. Les liens GitHub expirent avec les journaux (90 jours, voir [github-actions-log-retention](github-actions-log-retention.md)).

**Si le réseau tombe à la soutenance** : une vidéo courte de chaque run (vert et rouge) et les captures, en local. Avec Jenkins, rejouer en direct sur le clone local, après avoir rempli les caches la veille et essayé une fois réseau coupé (Trivy sans mise à jour de sa base).

## Les mesures du 25/12/2026

Même travail des deux côtés : détection des modules, Gitleaks, Trivy, construction, tests et images de Catalog et d'Order. Sonar et le déploiement, que GitHub Actions est seul à faire, sont comptés à part.

### Durées

En secondes, dans l'ordre des passages.

| | Attente avant le départ | Durée | Médiane de la durée |
|---|---|---|---|
| GitHub Actions, 4 CPU par machine | 7, 6, 7, 7 | 112, 122, 107, 130 | 117 |
| Jenkins, caches vidés | — | 86, 91, 94 | 91 |
| Jenkins, caches gardés | 38, 28, 30 | 42, 41, 40 | 41 |

- **GitHub Actions** : commits `b9df35c` (1 passage) et `7d0a59c` (3), qui ne diffèrent que par des documents, des commentaires et une règle de branche. Du début du premier job à la fin du dernier, sans compter les jobs des autres modules. Avec tous les modules, Sonar et le déploiement dans Minikube : 359, 313, 355 et 383. La veille, dépôt encore privé, donc sur 2 CPU : 115 et 142.
- **Jenkins** : `b9df35c`, dont la Saga a été retirée pour ne garder que ces deux services, sur un PC de 20 CPU et 32 Go. Au premier passage, le build est lancé au démarrage : il n'y a pas d'attente à mesurer. Ensuite, Jenkins regarde le dépôt chaque minute. Il démarre en 13, 6 et 7 s.

| Étape, médiane | GitHub Actions | Jenkins, caches vidés | Jenkins, caches gardés |
|---|---|---|---|
| Trivy sur les fichiers | 66 | 32 | 8 |
| Construction et tests des deux services | 48 et 49, en même temps | 39 | 29 |
| Images des deux services et leur scan | 58 et 86, en même temps | 18 | 2 |

GitHub donne une machine à chaque job : ces durées ne s'additionnent pas, et chacune compte l'installation des outils. Les images y sont aussi publiées. Jenkins fait les étapes l'une après l'autre, avec des outils déjà là.

### Résultat

Le même : 219 tests réussis (Catalog 66, Order 153), aucun constat de Gitleaks ni de Trivy.

### Un test en échec

La même faute des deux côtés : un centime changé dans la valeur qu'attend un test d'Order, sur une branche d'essai supprimée depuis.

- **Jenkins** : build rouge 37 s après son départ, 218 tests réussis et 1 en échec, images non construites. Le nom du test est [sur la page du build](../captures/ci-cd/jenkins-red-build.png) ; la valeur attendue, la valeur reçue et la ligne sont [un clic plus loin](../captures/ci-cd/jenkins-failed-test.png).
- **GitHub Actions** : CI rouge en 1 min 52 s, tous modules compris ([run 51806985845](https://github.com/GoodFood-Alexis-Lukas-Gabriel/goodfood/actions/runs/51806985845)). [La page du run](../captures/ci-cd/github-red-run.png) montre le job d'Order en rouge et « Process completed with exit code 1 », sans le nom du test. Le nom, les deux valeurs et la ligne sont dans le journal du job, au milieu de 286 lignes. La cause : l'action qui publie les résultats n'a pas le droit de le faire (« Resource not accessible by integration »). Réglé depuis par GF-97 ([note](github-actions-test-report.md)).

### Ce que chaque solution demande

| | GitHub Actions | Jenkins |
|---|---|---|
| Fichiers propres à la solution, sans les lignes vides ni les commentaires | 368 lignes (`ci.yml`, `security.yml`, `cd.yml`), déploiement compris | 276 lignes, plus 226 pour figer 75 greffons |
| Mémoire au pic | Rien sur le poste | 1 536 Mio pour Jenkins (son plafond), 2 437 à 2 709 pour le second Docker (plafond 3 072) |
| Disque | Rien sur le poste | 5,5 Gio de caches et 1,7 Go d'images |

## Recommandation

Jenkins local, pour trois raisons :

1. **Le contraste donne la matière notée** : service en ligne contre serveur à soi. Avantages et inconvénients sortent d'eux-mêmes (entretien et sécurité d'un côté, quota et dépendance de l'autre).
2. **Aucun tiers** : ni compte, ni carte, ni miroir, ni copie du code des trois membres ailleurs.
3. **Démontrable sans réseau** et capable de viser notre Minikube.

Son prix : plus de travail que GitLab, de la mémoire prise à côté de Minikube, et un serveur à sécuriser. **Repli proposé** : si le premier module n'est pas vert dans Jenkins à la fin de la première séance de travail, ou si la mémoire ne suffit pas, passer à GitLab CI avec un runner à nous (les scripts communs servent tels quels). Depuis l'essai du 22/12, Order est vert : seule la mémoire peut encore y conduire. Si la priorité est le moins de travail possible, GitLab CI sur les machines de GitLab est le meilleur choix, sous réserve du compte.

Ordre proposé : scripts communs, Jenkins sur les étapes 1 à 4, images, mesures, puis déploiement s'il reste du temps.

## Sources

Les liens sont dans le texte, lus le 22/12/2026. Pages de documentation lues par leur source (dépôts `gitlab-org/gitlab`, `jenkins-infra/jenkins.io`, `jenkinsci/git-plugin`, `argoproj/argo-cd` branche `stable`, `testcontainers/testcontainers-dotnet`, `nektos/act-docs`). Versions publiées lues par les API : Jenkins LTS 2.580.3, GitLab Runner 19.5.6, Argo CD 3.6.7, Dagger 1.0.0. Dans le dépôt : consigne, grille, workflows, `detect-modules.sh` ; sur les branches des PR #31 à #37 : `Dockerfile`, charts, projets de test.

## Limites

- Jenkins a été essayé sur un seul poste, sous Linux, avec des modules .NET. Windows et macOS ne seront pas essayés : Jenkins est réservé à Linux (choix du 27/12/2026, D-08). Pas essayés non plus : le déploiement, le dépôt lu sur GitHub. Ni GitLab ni Argo CD n'ont été essayés.
- Ce que gitlab.com demande à la création d'un compte n'est pas connu avant de le faire.
- Les points marqués `DÉDUIT`, `INCONNU` ou `NON VÉRIFIÉ` ci-dessus.

## Pourra resservir pour

GF-69 (décision D-08), GF-98 (Jenkins dans le dépôt, scripts communs, mesures et comparaison), la préparation de la soutenance (comparaison CI/CD), GF-65 (déploiement : push contre GitOps).
