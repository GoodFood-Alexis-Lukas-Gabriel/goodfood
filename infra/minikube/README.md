# Minikube : le cluster de GoodFood sur son poste

`start-cluster.sh` démarre un cluster Kubernetes sur son PC, pour y déployer et y tester les services.
Les postes de l'équipe et la CD lancent ce même script : mêmes versions, mêmes addons
(décision D-11 du [livret](../../docs/livret-scrum.md)).

Les valeurs (versions, CPU, mémoire, nom du profil) ne sont écrites que dans
[`cluster-settings.sh`](cluster-settings.sh). Plus bas, `<profil>` est la valeur de
`GOODFOOD_MINIKUBE_PROFILE` ; le script affiche à la fin les commandes avec le vrai nom.

## Prérequis

- Docker, avec assez de mémoire pour le cluster et une marge : le script dit combien. Docker Desktop
  n'a par défaut que la moitié de la mémoire du PC (« Si le script s'arrête » montre comment lui en
  donner plus) ;
- `jq` ;
- minikube, à la version exacte de `cluster-settings.sh` : le script refuse les autres ;
- pour déployer ensuite, Helm à la version du même fichier, et `kubectl`. Docker Desktop apporte
  `kubectl` ; sous Linux, voir « Se servir du cluster ».

Toutes les commandes se lancent depuis la racine du dépôt et, sous Windows, dans **Git Bash**.

### Windows

1. Installer [Docker Desktop](https://docs.docker.com/desktop/setup/install/windows-install/) et
   [Git pour Windows](https://gitforwindows.org/), qui apporte Git Bash.
2. Dans **Git Bash** :

   ```bash
   source infra/minikube/cluster-settings.sh
   winget install --exact --id Kubernetes.minikube --version "$GOODFOOD_MINIKUBE_VERSION"
   winget install --exact --id Helm.Helm --version "$GOODFOOD_HELM_VERSION"
   winget install --exact --id jqlang.jq
   ```

3. Fermer Git Bash et le rouvrir, pour qu'il trouve les nouveaux outils.

### Linux

1. Installer [Docker Engine](https://docs.docker.com/engine/install/) depuis le dépôt de Docker, puis le
   rendre utilisable par son compte, au choix :
   - **Docker rootless**, sans droits root. Essayé sous Fedora 44 :

     ```bash
     sudo dnf install docker-ce-rootless-extras slirp4netns
     dockerd-rootless-setuptool.sh install -f
     docker context use rootless
     systemctl --user enable docker
     ```

     Ne pas oublier `slirp4netns` : sans lui, Docker peut choisir `pasta`, qui n'ouvre pas sur le PC
     les ports que minikube utilise. La création du cluster échoue alors avec `DRV_CREATE_TIMEOUT`,
     après deux essais de 6 minutes. Pour vérifier : `docker version` affiche
     `NetworkDriver: slirp4netns`. Sinon, relancer Docker : `systemctl --user restart docker`.
   - **le groupe `docker`** ([doc de Docker](https://docs.docker.com/engine/install/linux-postinstall/)).
     Plus simple, mais tout programme lancé par son compte peut alors devenir root. La même page
     montre comment n'ouvrir ce groupe qu'à la demande, avec `newgrp`.
2. Installer minikube :

   ```bash
   source infra/minikube/cluster-settings.sh
   curl -fL -o /tmp/minikube "https://github.com/kubernetes/minikube/releases/download/v$GOODFOOD_MINIKUBE_VERSION/minikube-linux-amd64"
   sudo install /tmp/minikube /usr/local/bin/minikube
   ```

3. Installer `jq` avec les paquets du système, et Helm depuis sa
   [page des versions](https://github.com/helm/helm/releases).

### macOS (pas encore essayé)

Installer [Docker Desktop](https://docs.docker.com/desktop/setup/install/mac-install/), `jq`
(`brew install jq`), puis minikube et Helm depuis leurs pages des versions
([minikube](https://github.com/kubernetes/minikube/releases),
[Helm](https://github.com/helm/helm/releases)) : Homebrew n'a que la dernière version de minikube.

## Démarrer

```bash
bash infra/minikube/start-cluster.sh
```

Sous Windows, la lancer dans Git Bash. Dans PowerShell, `bash` est celui de WSL, qui ne trouve pas les
outils installés plus haut : la commande échoue. Pour rester dans PowerShell, appeler le `bash` de Git
par son chemin :

```powershell
& "C:\Program Files\Git\bin\bash.exe" infra/minikube/start-cluster.sh
```

Le script vérifie d'abord le poste ; s'il refuse, il n'a rien changé. Il démarre ensuite le cluster,
puis attend que `metrics-server` réponde. Le cluster est prêt quand il affiche la charge du nœud
(`kubectl top nodes`). Le premier démarrage télécharge environ 900 Mo.

Pour d'autres CPU ou une autre mémoire (en Mio), les donner devant la commande. Par exemple, sur un PC
plus petit :

```bash
GOODFOOD_MINIKUBE_CPUS=2 GOODFOOD_MINIKUBE_MEMORY_MIB=4096 bash infra/minikube/start-cluster.sh
```

Dans PowerShell, les écrire avant la commande, une par ligne : `$env:GOODFOOD_MINIKUBE_MEMORY_MIB = 4096`.

Pour la démo, avec tous les services et la supervision en même temps, demander au contraire plus de
mémoire, par exemple 8192.

Un cluster garde les CPU et la mémoire de sa création : redonner les mêmes valeurs à chaque
démarrage, ou les écrire avec `export` dans son `~/.bashrc`.

## Se servir du cluster

- **`kubectl` et Helm** visent ce cluster dès que le script a fini. Pour y revenir depuis un autre
  cluster : `kubectl config use-context <profil>`.
- **`minikube`** vise un autre profil par défaut : ajouter `-p <profil>` à chaque commande, ou lancer
  une fois `minikube profile <profil>`.
- **`kubectl` absent, trop ancien ou trop récent** : écrire `minikube kubectl -p <profil> --` à la
  place de `kubectl`. Il doit être à une version mineure près de celle du cluster
  ([règle de Kubernetes](https://kubernetes.io/releases/version-skew-policy/#kubectl)).
- **Ouvrir un service depuis son PC** : l'adresse du cluster (`minikube ip`) ne répond pas avec Docker
  Desktop ni avec Docker rootless. Passer par l'une de ces deux commandes, et garder le terminal ouvert :

  ```bash
  minikube service <service> -n <namespace> --url -p <profil>
  kubectl port-forward -n <namespace> svc/<service> 8080:80
  ```

  La première affiche l'adresse à ouvrir. La seconde ouvre `http://localhost:8080`, si le service
  écoute sur le port 80.
- **Arrêter** le cluster, en gardant ses données : `minikube stop -p <profil>`.
- **Effacer** le cluster et ses données : `minikube delete -p <profil>`.

## Si le script s'arrête

| Message | À faire |
|---|---|
| « Introuvable dans le PATH » ou « minikube … trouvé, … attendu » | Installer l'outil ou la version demandée (« Prérequis »), puis rouvrir le terminal. |
| Un message de WSL, comme « execvpe(/bin/bash) failed », ou un outil « Introuvable » alors qu'il est installé | Sous Windows, c'est le `bash` de WSL qui a répondu : passer dans Git Bash (« Démarrer »). |
| « Docker ne répond pas » | Démarrer Docker Desktop. Sous Linux, voir « Prérequis ». |
| « Mémoire libre : … » | Fermer des programmes, ou demander moins de mémoire (« Démarrer »). |
| « Docker n'a que … Mio en tout » | Demander moins de mémoire, ou en donner plus à Docker, qui n'a par défaut que la moitié de celle du PC (voir dessous). |
| « minikube juge le profil … invalide » | Vu après un démarrage raté : lancer la commande `minikube delete` affichée, puis recommencer. |
| « Le profil … existe avec d'autres réglages » | Redonner les CPU et la mémoire du cluster, ou l'effacer. Le script n'efface jamais rien lui-même. |

Donner à Docker un peu plus que la mémoire demandée par le script (10 Go dans cet exemple) :

- sous Windows avec WSL 2, le cas courant : écrire ces deux lignes dans `%UserProfile%\.wslconfig`,
  lancer `wsl --shutdown`, puis redémarrer Docker Desktop
  ([doc de Microsoft](https://learn.microsoft.com/fr-fr/windows/wsl/wsl-config)) ;

  ```ini
  [wsl2]
  memory=10GB
  ```

- sinon : réglages de Docker Desktop, *Resources*.

Le code de sortie est 0 quand le cluster est prêt. Les codes propres au script sont les constantes
`EXIT_*`, en tête de [`start-cluster.sh`](start-cluster.sh). Tout autre code vient de minikube, de
Docker ou d'une erreur imprévue : le message est juste au-dessus.

## Limites

- Sous Windows, le script a été essayé avec un Docker installé dans WSL 2, sur une machine de GitHub
  (22/12/2026). Il ne l'a pas encore été avec Docker Desktop, ni sur un PC de l'équipe.
- La mémoire libre n'est mesurée que sous Linux. Ailleurs, le script ne vérifie que la mémoire
  totale de Docker.
- Les CPU et la mémoire demandés sont des plafonds que Docker applique au cluster. Kubernetes, lui,
  croit avoir toute la machine (`kubectl describe node`) : il ne refuse pas un pod de trop. Si les
  pods dépassent la mémoire du cluster, le système en arrête un (pas essayé).
- `metrics-server` ne mesure que toutes les 60 secondes : compter une à deux minutes avant les
  premières valeurs.
- Les NetworkPolicy sont appliquées (essayé le 22/12/2026), même si la doc de minikube dit le
  contraire de kindnet, le réseau de ce cluster.
- Les versions et les réglages sont les mêmes partout, mais quelques détails changent d'un poste à
  l'autre, comme l'adresse du cluster ou le swap
  ([liste](../../docs/recherches/minikube-bootstrap.md#différences-qui-restent-entre-les-postes)).

## Changer une version, écrire un autre script

Une version se change seulement dans `cluster-settings.sh` ; la CD la lit au même endroit.

Un script qui vise ce cluster (déploiement, secrets, supervision, HPA) charge ce fichier et lit ses
variables, au lieu d'écrire le nom du profil ou une version :

```bash
source infra/minikube/cluster-settings.sh
minikube -p "$GOODFOOD_MINIKUBE_PROFILE" status
```
