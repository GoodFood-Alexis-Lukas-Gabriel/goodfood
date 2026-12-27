# Jenkins : la seconde CI de GoodFood, sur son poste

Jenkins est un serveur qu'on installe soi-même. À chaque commit, il refait le travail de GitHub
Actions : trouver les modules, chercher les secrets et les failles, construire, tester, fabriquer les
images. GoodFood s'en sert pour comparer deux solutions de CI (décision D-08 du
[livret](../../docs/livret-scrum.md)) : [ce que la comparaison montre](../../docs/ci-cd.md#la-comparaison).

Trois mots reviennent dans ses pages :

- un **build** : un passage sur un commit, l'équivalent d'un *run* de GitHub Actions ;
- un **job** : ce que Jenkins surveille. Il n'y en a qu'un ici, `goodfood`, avec une page par branche ;
- le **[`Jenkinsfile`](Jenkinsfile)** : la liste des étapes d'un build, comme un fichier de
  `.github/workflows/`.

Toutes les commandes se lancent depuis la racine du dépôt et, sous Windows, dans **Git Bash**.

## Prérequis

- Docker, Git et `jq`, installés comme pour [Minikube](../minikube/README.md#prérequis). La commande
  `docker compose version` doit répondre : Docker Desktop apporte Compose ; sous Linux, c'est le paquet
  `docker-compose-plugin` ;
- assez de mémoire libre : le script dit combien (un peu moins de 6 Go). Un PC de 16 Go fait tourner
  Jenkins ou Minikube, pas les deux en même temps. Sous Windows et macOS,
  [arrêter Minikube](../minikube/README.md#se-servir-du-cluster) avant : le script n'y voit pas la
  mémoire déjà prise ;
- environ 7 Go de disque ;
- pas de jeton dans l'adresse du dépôt, car un build peut la lire : `git remote -v` ne doit rien montrer
  entre `https://` et `github.com` ;
- sous Linux seulement :
  - Docker **rootless** : `docker info` doit citer `rootless`. Si Docker tourne en root, ne pas démarrer
    Jenkins : un paquet piégé pourrait devenir root sur le PC (limite DL-27 du
    [livret](../../docs/livret-scrum.md)) ;
  - un dossier `.git` que tous les comptes du PC peuvent lire, car Jenkins le lit avec un autre compte :
    dans la réponse de `ls -ld .git`, les droits doivent finir par `r-x`, comme `drwxr-xr-x`. Fedora ajoute
    un point à la fin : il ne compte pas.

## Démarrer

1. Lancer le script :

   ```bash
   bash infra/jenkins/start-jenkins.sh
   ```

   Dans PowerShell, appeler Git Bash par son chemin, comme pour
   [Minikube](../minikube/README.md#démarrer).

   Le script vérifie d'abord le poste ; s'il refuse, il n'a rien changé. La première fois, il télécharge
   environ 500 Mo et construit l'image de Jenkins. Jenkins est prêt quand ces lignes s'affichent :

   ```text
   Jenkins est prêt : http://127.0.0.1:18080
   Compte : admin
   Mot de passe : …
   ```

2. Ouvrir cette adresse et se connecter avec ce compte et ce mot de passe. On doit voir le job
   `goodfood`.
3. Cliquer sur `goodfood`. On doit voir une ligne par branche suivie. Leur premier build part tout seul,
   en une minute environ. Si la page reste vide, `dev` n'a pas encore le `Jenkinsfile` sur ce PC : la
   mettre à jour (« Faire construire une branche »). Sous Linux, Jenkins peut aussi ne pas avoir le droit
   de lire `.git` (« Prérequis »).
4. Cliquer sur une branche, sur le numéro d'un build (`#1`), puis sur *Pipeline Overview* dans le menu de
   gauche. On doit voir ses étapes dans l'ordre : `Detect modules`, `secrets`, `dependencies`, `build`,
   `image`. En vert, tout est passé ; en rouge, voir « Lire un échec ».

Relancer le script change le mot de passe et garde l'historique des builds. Attendre d'abord la fin d'un
build en cours : la relance l'interrompt.

## Faire construire une branche

Jenkins lit les commits du dépôt cloné sur le PC, pas ceux de GitHub : pas besoin de pousser, mais une
modification sans commit ne compte pas. Il suit `dev` et les branches dont le nom contient `GF-98`, si
elles ont le `Jenkinsfile`.

1. Donner à Jenkins un commit à construire :
   - pour `dev` : `git pull` si c'est la branche ouverte, sinon `git fetch origin dev:dev` ;
   - pour une autre branche, lui donner un second nom qu'il suit. La même commande sert à chaque nouveau
     commit : `git branch --force test/GF-98-essai <branche>`.
2. Attendre une minute au plus. On doit voir un nouveau build sur la page de la branche.

## Lire un échec

Un build s'arrête à la première étape qui échoue ; les suivantes ne se lancent pas. Ouvrir le build, puis
*Pipeline Overview*, puis l'étape rouge, et lire son journal depuis le début : la fin montre souvent une
conséquence, pas la cause.

| Étape rouge | Ce qu'on y lit | Ce que ça veut dire |
|---|---|---|
| `Detect modules` | « Aucun module .NET sur cette branche » | Jenkins ne construit que les modules .NET, et cette branche n'en a pas (« Limites »). |
| `secrets` | Une règle, un fichier, une ligne et un commit ; la valeur est masquée | Gitleaks a trouvé un secret dans l'historique de la branche. S'il est vrai, le remplacer tout de suite : le retirer du fichier ne l'efface pas de l'historique. |
| `dependencies` | `awk: cannot open "services/…/Dockerfile"` | Ce module n'a pas de `Dockerfile`, où Jenkins lit avec quel SDK le construire. La branche reste rouge tant qu'il n'en a pas : c'est le cas de `dev` quand le code d'un service arrive avant son `Dockerfile`. |
| `dependencies` ou `image` | Un tableau avec `HIGH` ou `CRITICAL` | Trivy a trouvé une faille déjà corrigée, un mauvais réglage ou un secret. Pour une faille, le tableau donne le paquet et la version à prendre. |
| `build` | Un ou plusieurs tests en échec | Leur nom est aussi sur la page du build. |
| `build` | « No MSTest TRX test report files were found », puis une longue trace Java | C'est une conséquence : la construction a échoué avant les tests. La cause est plus haut. |

## Arrêter

À faire après chaque usage (« Limites » dit pourquoi), de n'importe quel dossier :

```bash
docker compose -p goodfood-jenkins down
```

On doit voir les deux conteneurs passer à « Removed ». L'historique et les fichiers téléchargés restent
pour la fois suivante. Pour les effacer aussi, ajouter `--volumes`.

## Sans réseau

1. La veille, avec le réseau : démarrer Jenkins, attendre un build vert de la branche à montrer, puis
   l'arrêter. Tout ce que ce build a téléchargé reste sur le PC.
2. Le jour même :

   ```bash
   bash infra/jenkins/start-jenkins.sh --offline
   ```

   Avec cette option, l'image de Jenkins n'est pas reconstruite, et ni Trivy ni NuGet ne cherchent
   de nouvelles failles en ligne.

Un paquet ajouté depuis la veille ferait échouer le build : il faudrait le télécharger.

## Si le script s'arrête

| Message | À faire |
|---|---|
| « Introuvable dans le PATH » | Installer l'outil (« Prérequis »), puis rouvrir le terminal. Sous Windows, vérifier qu'on est bien dans Git Bash. |
| « La commande « docker compose » ne marche pas » | Installer Compose (« Prérequis »). |
| « Docker ne répond pas » | Démarrer Docker Desktop. Sous Linux, voir « Prérequis ». |
| « Pas de branche dev dans ce clone » | Lancer la commande affichée, puis recommencer. |
| « Mémoire libre : … » | Fermer des programmes, ou arrêter Minikube. |
| « Docker n'a que … Mio en tout » | Donner plus de mémoire à Docker ([comment faire](../minikube/README.md#si-le-script-sarrête)). |
| « remount-ro … operation not permitted », sous Linux | Le dépôt est dans `/tmp`, que Docker rootless ne peut pas ouvrir en lecture seule ; un disque externe peut poser le même problème. Le cloner dans son dossier personnel. |

Tout autre message vient de Docker. Si le script se termine par « Jenkins n'a pas fini de démarrer » :

1. Chercher la cause dans le message juste au-dessus, puis dans le journal de Jenkins :
   `docker compose -p goodfood-jenkins logs jenkins`.
2. Arrêter Jenkins (« Arrêter »), même s'il ne répond pas : des conteneurs peuvent être restés allumés.
   Le script affiche aussi la commande.

## Mettre à jour

- **Jenkins et son second Docker** : Dependabot ouvre une PR. La CI ne construit pas cette image : avant de
  fusionner, démarrer Jenkins depuis la branche de la PR.
- **Gitleaks** : Dependabot ouvre une PR. GitHub Actions lance la même image, écrite dans le
  [`Dockerfile`](Dockerfile) : le job `secrets` de cette PR l'essaie donc déjà de son côté.
- **Trivy** : à la main, quand son action GitHub change de version. Le journal du job `dependencies` donne
  la version à écrire dans le `Dockerfile`, et `docker buildx imagetools inspect <image>:<version>` donne
  son empreinte (`Digest`).
- **Les greffons**, les extensions de Jenkins : à la main dans [`plugins.yaml`](plugins.yaml). Jenkins
  allumé, cette commande affiche toute la liste avec les dernières versions :

  ```bash
  MSYS_NO_PATHCONV=1 docker compose -p goodfood-jenkins exec jenkins jenkins-plugin-cli \
    --plugin-file /usr/share/jenkins/ref/plugins.yaml --available-updates --output yaml
  ```

  La recopier sous l'en-tête du fichier, puis relancer le script et attendre un build vert.
  `MSYS_NO_PATHCONV=1` empêche Git Bash de changer `/usr/share/…` en chemin Windows.

## Limites

- **Un build exécute du code téléchargé.** Tant que Jenkins est allumé, un paquet piégé qu'il construit
  peut atteindre le compte de la personne sur ce PC, avec sa clé SSH et son jeton GitHub. Ne l'allumer que
  pour s'en servir (limite DL-27 du [livret](../../docs/livret-scrum.md)).
- **.NET seulement.** Jenkins ne construit pas les autres modules ; la page du build les nomme. Trivy n'y
  lit pas non plus toutes les bibliothèques Java, sans que le build devienne rouge : pour elles, seul
  compte le job `dependencies` de GitHub Actions, qui les télécharge avant.
- **Rien ne sort du PC.** Les images construites restent dans Jenkins : il ne publie rien, ne déploie rien
  et n'affiche rien sur la PR. L'analyse Sonar reste à GitHub Actions.
- **Pas encore essayé sous Windows ni sous macOS**, seulement sous Linux avec Docker rootless.
- **Sans réseau**, l'essai a été fait en coupant le réseau de Docker, pas celui du PC.
