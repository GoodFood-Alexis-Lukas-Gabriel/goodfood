# Minikube : démarrer le même cluster sur chaque poste et dans la CD

Piste, pas une décision (voir le README de ce dossier). Ce qui a été retenu pour GF-64 est dans [`infra/minikube/`](../../infra/minikube/README.md) et à la ligne « Cluster Minikube » de [`consignes-et-decisions.md`](../consignes-et-decisions.md#décisions-confirmées-avec-lutilisateur).

## Question

Du 20 au 22/12/2026, pour GF-64 (décision D-11 du [livret](../livret-scrum.md)). Que faut-il figer et vérifier pour que le même cluster Minikube démarre sur chaque poste, sous Linux comme sous Windows, et dans la CD, avec metrics-server ? Qu'est-ce qui peut l'en empêcher ? Complété le 23/12 pour GF-65 : charger une image du poste, et ce que deviennent les disques des pods.

## Réponse

### Sans réglages figés, deux postes n'ont pas le même cluster

Valeurs par défaut de minikube avec le driver docker :

| minikube | Kubernetes | Runtime | Réseau (CNI) |
|---|---|---|---|
| 1.38.0 | v1.35.0 | docker | bridge |
| 1.39.0 | v1.37.0 | containerd | kindnet |

Figer la version de minikube ne suffit pas : écrire aussi les trois autres valeurs évite qu'une montée de minikube les change sans qu'on le voie.

### Un cluster existant garde ses réglages

- minikube garde les CPU et la mémoire de la création, avec un simple avertissement (« You cannot change the memory size for an existing minikube cluster »). Un script qui ne compare pas annonce donc des valeurs fausses.
- Sans `-p`, une commande `minikube` vise le profil `minikube`. `minikube start -p <nom>` ne change pas ce profil actif ; `minikube profile <nom>` le fait.
- `minikube profile list` sort en erreur quand il n'y a pas de profil. Avec `-o json`, elle rend deux listes vides.
- `minikube delete` retire aussi du `kubeconfig` le contexte qui porte le nom du profil.

### CPU et mémoire : ce qui est vraiment limité

Mesuré le 22/12 sous Fedora 44 (20 CPU, 31 889 Mio), avec 4 CPU et 8 192 Mio demandés :

| | Demandé | Appliqué par Docker | Vu par Kubernetes |
|---|---|---|---|
| CPU | 4 | aucune limite, si on s'en tient à `minikube start` | 20 |
| Mémoire | 8 192 Mio | 8 192 Mio, plus autant de swap | 31 889 Mio |

- **CPU.** Sous Linux avec cgroup v2, donc sur une distribution récente, minikube ne transmet pas `--cpus` à Docker : il ne cherche que les fichiers de cgroup v1. Il note pourtant « 4 CPU » dans le profil. Même code sur sa branche principale le 22/12. `docker update --cpus=4 <profil>`, lancé après le démarrage, pose la limite ; elle reste après un arrêt et une reprise. Sous Windows et macOS, minikube la transmet (`DÉDUIT` du code).
- **Kubernetes croit avoir toute la machine.** Il ne refuse donc pas un pod de trop. Si les pods dépassent la mémoire du cluster, le noyau en arrête un (`DÉDUIT`). À garder en tête pour la démonstration du HPA.

### Mémoire

- `--memory` est un plafond, pas une réservation : le cluster vide prend environ 560 Mio (mesuré avec `docker stats`), le reste est pour les services. Une fois les services installés, Kubernetes en compte 944 en dehors de leurs pods (`kubectl top`, 23/12) : partir de ce chiffre pour savoir ce qui tient.
- minikube refuse une demande plus grande que la mémoire totale de la machine ou de Docker, et un Docker qui a moins de 1 800 Mio. Il ne regarde pas la mémoire libre, ne garde pas de marge et ne dit pas où donner plus de mémoire à Docker (`DÉDUIT` du code).
- Quand une machine Linux manque de mémoire, le noyau tue des programmes, Docker compris.
- La mémoire libre se lit dans `/proc/meminfo` (`MemAvailable`), sous Linux seulement. Le fichier que Git Bash présente n'a pas cette ligne. Son `MemFree` donne la mémoire physique libre de Windows (`DÉDUIT` du code), pas celle de la machine virtuelle de Docker.
- `--memory=max` et `--memory=no-limit` existent, mais le plafond changerait d'une machine à l'autre (`DÉDUIT` du code), alors que D-11 veut des ressources fixées.

### metrics-server

- `minikube start --wait=all` rend la main avant qu'il soit prêt : dans le run CD 50688440141, minikube écrit « Done! » à 22:30:04 et le pod est à `0/1` à 22:30:05. Il faut attendre que `kubectl top nodes` réponde.
- L'addon ne mesure que toutes les 60 secondes. Sur le poste, les premières valeurs arrivent un peu plus d'une minute après la création du cluster. Depuis GF-80, `start-cluster.sh` passe à 15 secondes, pour que le HPA réagisse plus tôt ([note](kubernetes-autoscaling.md)).

### Ce que minikube lit et rend

- Toute variable d'environnement `MINIKUBE_<option>` règle minikube lui-même : les variables d'un script doivent avoir un autre préfixe.
- `minikube start` rend 1, 2 ou un code à partir de 10 (`DÉDUIT` du code). Les codes 3 à 7 sont réservés à `minikube status` : un script peut prendre 3 et 4 pour ses propres erreurs.
- `kubectl` doit être à une version mineure près de celle du cluster. Sur le poste de l'essai, il était trop ancien (1.35.8 pour Kubernetes 1.37.0) et minikube l'a signalé. `minikube kubectl --` télécharge la bonne version.

### Dans la CD

- Le runner d'un dépôt privé a 2 CPU et 8 Go. minikube y prend de lui-même 3 072 Mio : un quart de la mémoire, avec ce plancher.
- `medyagh/setup-minikube` ne se sert de son cache que quand elle démarre elle-même le cluster. S'en passer ne ralentit pas la création : 87 secondes entre l'installation de minikube et « Done! » (run 51153079195), contre 95 avec l'action et son cache (run 50688440141). Un seul run de chaque, donc un ordre de grandeur.
- Le script attend ensuite les métriques, 71 secondes dans ce run. Le démarrage prend donc environ une minute de plus qu'avec l'action, qui n'attendait pas metrics-server.
- Dans les deux runs, minikube prévient que le disque du runner est presque plein (« 87% of capacity »), sans s'arrêter. À surveiller quand les images des services s'y ajouteront : celles de Catalog, d'Order, de PostgreSQL et de RabbitMQ prennent 617 Mio dans le nœud (mesuré le 23/12).
- `medyagh/setup-minikube` et `azure/setup-helm` ajoutent elles-mêmes le « v » devant la version.
- Le `kubectl` de l'image du runner (1.37.4 le 20/12) convient à Kubernetes 1.37.0.

### Rendre Docker utilisable sous Linux

Par défaut, seul root peut se servir de Docker Engine.

| Façon | Ce qu'elle donne |
|---|---|
| Docker rootless | Docker tourne sous son compte, sans droits root. Retenu sur le poste de Gabriel (Fedora 44) |
| Groupe `docker` | Le plus simple, mais tout programme du compte peut devenir root |
| `newgrp docker` à la demande | Mêmes droits root, seulement dans le terminal où on l'ouvre |
| kvm2, une machine virtuelle | Un autre driver que la CD |
| Podman | Driver « experimental » de minikube |
| Docker Desktop pour Linux | Docker Engine dans une machine virtuelle, avec KVM et au moins 4 Go de mémoire : plus lourd que Docker Engine seul |

### Docker rootless : le réseau peut empêcher la création du cluster

Constaté le 22/12 sur Fedora 44. `minikube start` échoue avec `DRV_CREATE_TIMEOUT` après deux essais de 6 minutes, alors que le nœud tourne et répond à l'intérieur de Docker.

Cause : Docker publie les ports du nœud sur des numéros qu'il choisit dans la plage éphémère, de 32768 à 60999. `pasta`, que Docker rootless prend quand il est installé et que `slirp4netns` ne l'est pas, ne transmet au poste que les ports hors de cette plage. minikube ne joint donc jamais son nœud.

Essais comparés sur le même poste, avec un serveur web au lieu de minikube :

| Réseau et pilote de ports | Port fixe | Port de la plage éphémère |
|---|---|---|
| `pasta` et `implicit` | répond | ne répond pas |
| `slirp4netns` et `builtin` | répond | répond |
| `gvisor-tap-vsock` et `builtin` | pas essayé | répond |
| `pasta` et `pesto` | pas essayé | répond |
| `pasta` et `builtin` | refusé par RootlessKit | refusé par RootlessKit |

Retenu : installer `slirp4netns`, puis redémarrer Docker rootless, qui le prend alors de lui-même. C'est le seul des couples qui répondent que ni Docker ni RootlessKit ne disent expérimental. `docker version` affiche le réseau en service (`NetworkDriver`). Avec ce réseau, minikube crée le cluster en 40 secondes, images déjà téléchargées.

### Windows

Essayé le 22/12 sur des machines Windows de GitHub (Windows Server 2025, 2 CPU, 8 Go), avec un Docker Linux installé dans WSL 2. Docker Desktop n'a pas été essayé, et le cluster n'avait que 2 CPU et 3 072 Mio, faute de place.

**Le script marche.** Depuis PowerShell 5.1, avec le `bash` de Git, le cluster est créé et ses métriques affichées en 159 s. Le script rend encore 0 quand on le relance :
- dans Git Bash, sur le cluster qui tourne, puis après `minikube stop` ;
- depuis PowerShell 7, après un arrêt brutal de WSL, comme sur un PC qui redémarre. Un service déployé avant est toujours là.

Avec d'autres CPU et une autre mémoire que ceux du cluster, il refuse (code 3), comme sous Linux.

- **Terminal.** Les commandes du projet sont écrites pour Git Bash. Dans PowerShell, `bash` est celui de WSL, parce que l'installateur de Git n'ajoute pas le sien au PATH. Ce qu'il répond :
  - sans distribution Linux : « Windows Subsystem for Linux has no installed distributions. » ;
  - avec une distribution sans bash, comme celle que Docker Desktop installe : « execvpe(/bin/bash) failed: No such file or directory » ;
  - avec Ubuntu : le script démarre dans Ubuntu, où il ne trouve ni minikube ni jq.

  Le `bash` de Git, appelé par son chemin complet, marche dans PowerShell 5.1 et 7 : mêmes refus, mêmes codes de sortie, accents lisibles, même dans un dossier dont le nom a des espaces et des accents.
- **Mémoire.** Docker n'a par défaut que la moitié de la mémoire du PC (mesuré : 3 914 Mio sur 8 187). Un PC de 16 Go en annonce environ 7 800 Mio (relevé public : « RAM : 16GB », « Total Memory: 7.623GiB »). Pour qu'un tel PC démarre le cluster sans réglage, la demande doit rester sous 6 776 Mio : ces 7 800, moins la marge de 1 024. Avec WSL 2, la limite ne se règle pas dans Docker Desktop, mais dans `%UserProfile%\.wslconfig` : avec `memory=5GB`, puis `wsl --shutdown`, Docker passe à 4 920 Mio. Avec Hyper-V, et sous macOS, elle se règle dans Docker Desktop.
- **Ports.** Docker Desktop ouvre lui-même sur le PC les ports publiés : le problème de Docker rootless ne s'y pose pas (`DÉDUIT`).
- **`jq.exe`.** Il finit ses lignes par un retour chariot de plus : le retirer avant de comparer une valeur.
- **Outils.** Les commandes winget du README installent minikube 1.39.0, Helm 4.3.3 et jq 1.8.2, et un terminal rouvert les trouve. Docker Desktop apporte `kubectl`.
- **Docker réglé sur les conteneurs Windows.** minikube refuse de démarrer (code 63, « docker container type is windows ») et laisse un profil invalide, à effacer avant de recommencer.

### Différences qui restent entre les postes

Les versions et les réglages du cluster sont les mêmes partout. Ces détails changent :

| | Linux, Docker rootless | Linux, Docker avec les droits root (la CD) | Windows et macOS |
|---|---|---|---|
| Adresse du nœud (`minikube ip`) | ne répond pas | répond | ne répond pas |
| Pilote de cgroup du nœud | `systemd` | `systemd` | `cgroupfs` |
| Swap permis au cluster | autant que sa mémoire | autant que sa mémoire | aucun |
| Protection des pods prioritaires quand la mémoire manque | réduite | normale | normale |

Observé le 22/12 : la première colonne, sauf l'effet de sa dernière ligne, et les trois premières lignes sous Windows, avec Docker dans WSL 2. Le reste est `DÉDUIT` du code et des docs.

- **Pilote de cgroup.** `minikube.exe` se croit toujours sur une machine en cgroup v1, d'où `cgroupfs`, même quand le nœud est en cgroup v2.
- **Swap.** Sous Linux avec cgroup v2, minikube ne pose pas de limite de swap, et Docker en permet alors autant que de mémoire. Les pods ne s'en servent pas par défaut (`NoSwap`).
- **Pods prioritaires.** Avec Docker rootless, minikube règle containerd sur `restrict_oom_score_adj = true`, parce qu'il n'a pas le droit de mieux protéger un pod que lui-même.

### Joindre un service du cluster depuis son PC

minikube passe par un tunnel sous Windows, sous macOS, dans WSL et avec Docker rootless : un service s'ouvre donc de la même façon sur tous nos postes. Essayé le 22/12 avec Docker rootless, puis sous Windows avec Docker dans WSL 2, sur un service nginx :
- l'adresse du nœud (`minikube ip`) ne répond pas ;
- `minikube service <service> --url` donne une adresse en `127.0.0.1` qui répond, tant que le terminal reste ouvert ;
- `kubectl port-forward` répond aussi.

### Charger dans le cluster une image construite sur le poste

- `minikube image load <image>` marche (essayé), mais garde une copie de chaque image dans `~/.minikube/cache/images` : 60 Mo pour Catalog, à chaque construction.
- Par un fichier (`docker save -o`, puis `minikube image load <fichier>`), rien ne reste sur le poste. Essayé, et retenu dans `deploy-goodfood.sh`.
- **La commande rend 0 même quand le chargement échoue** (lu dans le code). Un script relit donc les images du cluster avec `minikube image ls`.
- **`minikube image rm` sur une étiquette retire toutes celles de la même image**, celle en service comprise (essayé le 23/12). Deux constructions sans changement entre elles donnent la même image. Le pod qui tourne continue, mais ne pourrait plus redémarrer. D'où le conseil du [README](../../infra/minikube/README.md#essayer-sa-branche) : les retirer toutes, puis relancer le script.

### Le disque d'un pod peut revenir

Le disque que minikube donne à un pod est un dossier du nœud, nommé d'après le namespace et la demande de disque (PVC). Supprimer cette demande n'efface le dossier que si minikube l'a créé depuis son dernier démarrage : à chaque démarrage, il prend une nouvelle identité, et ne touche plus aux disques de l'ancienne. Après un `minikube stop` et une reprise, le disque suivant du même nom retrouve donc l'ancien contenu, mot de passe d'une base compris. Essayé le 23/12 avec un fichier : sans arrêt entre les deux, le nouveau disque est vide ; après un arrêt, l'ancien fichier est là. Pour repartir de zéro, vider la base elle-même ([`infra/data/`](../../infra/data/README.md#vider-une-base)), ou effacer le cluster.

### kindnet et les NetworkPolicy

Deux sources se contredisent :
- la doc de minikube, page datée du 31/01/2022 : kindnet « does not support Network Policies, by design » ;
- le code de la version que minikube 1.39.0 installe (`kindnetd:v20260820-69b56db7`) : il lance un contrôleur de NetworkPolicy.

**L'essai du 22/12 donne raison au code : kindnet les applique.** Un pod lit la page d'un serveur nginx ; avec une NetworkPolicy qui refuse toute entrée, la même demande expire ; la règle retirée, la page revient. Seule cette règle-là a été essayée, pas une règle qui n'autorise que certains pods. Si le contrôleur de kindnet tombe, le trafic passe sans filtre (réglage `FailOpen` dans son code).

### Écarté

- **`minikube config set`** : les réglages restent sur chaque poste, hors de Git.
- **mise ou asdf** : un outil de plus à installer sur chaque poste. À revoir si l'équipe veut aussi figer `kubectl`.
- **Une cible `make`**, que le ticket permettait : le dépôt n'a aucun Makefile, et `.github/scripts/detect-modules.sh` est déjà un script bash que la CI et les membres lancent.
- **Laisser l'action de la CD démarrer le cluster** : la CD n'essaierait jamais le script des postes, et l'attente de metrics-server serait écrite deux fois.
- **Une version PowerShell du script** : les mêmes contrôles écrits deux fois, alors que Git Bash sert déjà pour `detect-modules.sh`, et que les commandes des README sont écrites pour bash.

Pas fait, à revoir si un membre préfère rester dans PowerShell :
- **un lanceur `start-cluster.cmd`**, de quatre lignes, qui trouve le `bash` de Git et lui donne le script. Essayé le 22/12 dans PowerShell 5.1, PowerShell 7 et `cmd` : il marche, et rend le code du script. Il faudrait un lanceur par script ;
- **Git Bash comme terminal par défaut du projet dans VS Code** (`terminal.integrated.defaultProfile.windows`, dans `.vscode/settings.json`), pour tous les scripts à la fois, mais seulement dans VS Code. Pas essayé.

## Sources

Code et doc de minikube au tag v1.39.0 (`https://github.com/kubernetes/minikube/blob/v1.39.0/…`), lus du 20 au 22/12/2026 :
- valeurs par défaut : `pkg/minikube/constants/constants.go` l.37, `cmd/minikube/cmd/start.go#defaultRuntime`, `pkg/minikube/cni/cni.go#chooseDefault` ; les deux premiers aussi au tag v1.38.0 ;
- cluster existant et profils : `cmd/minikube/cmd/start_flags.go` l.914-920, `cmd/minikube/cmd/root.go` l.217, `cmd/minikube/cmd/config/profile.go` l.77, `cmd/minikube/cmd/config/profile_list.go` l.90-92, `cmd/minikube/cmd/delete.go#deleteContext` ;
- CPU et mémoire : `pkg/drivers/kic/oci/oci.go` l.230-258, `pkg/drivers/kic/oci/cgroups_linux.go` l.63-82 (swap), `cmd/minikube/cmd/start.go` l.1131-1217, `cmd/minikube/cmd/start_flags.go` l.115, l.175 et l.413-427 ;
- variables et codes de sortie : `cmd/minikube/cmd/root.go#setupViper`, `pkg/minikube/reason/exitcodes.go` l.37-59 ;
- metrics-server : `deploy/addons/metrics-server/metrics-server-deployment.yaml.tmpl` l.38 ;
- images et disques (23/12) : `pkg/minikube/machine/cache_images.go#DoLoadImages` (« Live pushes are not considered a failure »), `pkg/minikube/cruntime/cri.go#removeCRIImage` (`crictl rmi`), puis containerd 2.3.4, [`image_remove.go`](https://github.com/containerd/containerd/blob/v2.3.4/internal/cri/server/images/image_remove.go) (« Remove all image references. ») ; `pkg/storage/storage_provisioner.go` l.48-54, l.60 et l.103-105 ;
- Windows et tunnels : `pkg/minikube/detect/detect_nonlinux.go` l.21-24, `pkg/minikube/driver/driver.go#NeedsPortForward`, `site/content/en/docs/drivers/docker.md` ;
- autres différences entre les postes : `pkg/drivers/kic/oci/cgroups_other.go` l.25-27 et `pkg/drivers/kic/oci/oci.go` l.233-236 (swap), `cmd/minikube/cmd/start_flags.go` l.776-780 et `pkg/minikube/cruntime/containerd.go` l.137 (Docker rootless), puis la doc de Kubernetes sur le [swap](https://kubernetes.io/docs/concepts/cluster-administration/swap-memory-management/) et celle de containerd ([`restrict_oom_score_adj`](https://github.com/containerd/containerd/blob/main/docs/cri/config.md)) ;
- NetworkPolicy : `site/content/en/docs/handbook/network_policy.md` l.5 et l.18, `pkg/minikube/bootstrapper/images/images.go#KindNet`, puis `kubernetes-sigs/kind` au commit `69b56db7`, `images/kindnetd/cmd/kindnetd/main.go` l.225-264.

Autres :
- runs de la CD : 50688440141 du 20/12/2026 (cluster démarré par l'action, avec son cache) et 51153079195 du 22/12/2026 (cluster démarré par le script) ;
- actions de la CD : [`medyagh/setup-minikube`](https://github.com/medyagh/setup-minikube) v0.0.21 (`src/main.ts` l.13-15, `src/start.ts` l.8-11), [`azure/setup-helm`](https://github.com/Azure/setup-helm) v4.3.1 (`src/run.ts`) ; [runners de GitHub](https://docs.github.com/en/actions/reference/runners/github-hosted-runners), logiciels de l'image ([`actions/runner-images`](https://github.com/actions/runner-images), `ubuntu26/20261214.36`) ;
- `kubectl` : [écart de versions permis](https://kubernetes.io/releases/version-skew-policy/#kubectl), [`kubectl` et Docker Desktop](https://docs.docker.com/desktop/use-desktop/kubernetes/) ;
- Docker : [mémoire d'un conteneur](https://docs.docker.com/engine/containers/resource_constraints/), [groupe `docker` et `newgrp`](https://docs.docker.com/engine/install/linux-postinstall/), [Docker rootless](https://docs.docker.com/engine/security/rootless/) et son [tableau des réseaux](https://docs.docker.com/engine/security/rootless/troubleshoot/), [Docker Desktop pour Linux](https://docs.docker.com/desktop/setup/install/linux/), [réglages](https://docs.docker.com/desktop/settings-and-maintenance/settings/) et [réseau](https://docs.docker.com/desktop/features/networking/) de Docker Desktop ;
- limites, mémoire du cluster, accès à un service et NetworkPolicy : essais du 22/12/2026 sur le même poste (`docker inspect`, `docker stats`, `kubectl get node -o json`, minikube 1.39.0) ; [`docker update`](https://docs.docker.com/reference/cli/docker/container/update/) ;
- ports de Docker rootless : essais du 22/12/2026 sur Fedora 44 (Docker Engine 29.9.3, RootlessKit 3.3.0, slirp4netns 1.3.1), `/usr/bin/dockerd-rootless.sh` l.36-51 et l.123-166, `man pasta` (option `-t`) ;
- essais sous Windows du 22/12/2026, sur la branche `test/GF-64-windows-check`, supprimée depuis : runs [51159207676](https://github.com/GoodFood-Alexis-Lukas-Gabriel/goodfood/actions/runs/51159207676) (`bash` de WSL, conteneurs Windows, winget, `.wslconfig` ; Docker s'y est arrêté pendant la création du cluster) et [51160736377](https://github.com/GoodFood-Alexis-Lukas-Gabriel/goodfood/actions/runs/51160736377) (refus, lanceur, cluster) ;
- `bash` sous Windows : installateur de Git ([`install.iss`](https://github.com/git-for-windows/build-extra/blob/main/installer/install.iss) l.2219, « adds only some minimal Git wrappers to your PATH »), [distribution de Docker Desktop sans bash](https://github.com/anthropics/claude-code/issues/47070), [terminal par défaut de VS Code](https://code.visualstudio.com/docs/terminal/profiles) ;
- Windows : [`.wslconfig`](https://learn.microsoft.com/fr-fr/windows/wsl/wsl-config), [relevé d'un PC de 16 Go](https://github.com/docker/for-win/issues/13967), `/proc/meminfo` de Git Bash ([`git-for-windows/msys2-runtime`](https://github.com/git-for-windows/msys2-runtime), `winsup/cygwin/fhandler/proc.cc#format_proc_meminfo`), manifestes de [`microsoft/winget-pkgs`](https://github.com/microsoft/winget-pkgs).

## Limites

- Windows : ni Docker Desktop, ni un PC de l'équipe, ni les réglages par défaut (4 CPU, 6 144 Mio) n'ont été essayés. Que ces réglages passent sur un PC de 16 Go vient d'un calcul et d'un essai sous Linux avec un faux PC Windows.
- macOS : rien n'a été essayé.
- Un Docker installé dans WSL sans Docker Desktop peut s'arrêter seul : WSL éteint une distribution inactive après 15 secondes, puis sa machine virtuelle après 60 secondes (`instanceIdleTimeout` et `vmIdleTimeout` dans `.wslconfig`). C'est sans doute ce qui a arrêté Docker au premier essai (`DÉDUIT`) ; le second, avec ces deux délais à `-1`, n'a pas eu le problème.
- Docker rootless : essayé sur un seul poste, Fedora 44 avec SELinux en mode Enforcing.
- La machine de la soutenance n'est pas connue : la répétition s'y fait dans GF-85.

## Pourra resservir pour

GF-65 (chart Helm), GF-67 (secrets), GF-68 (HPA), GF-69 (seconde solution CI/CD), GF-78 (supervision), GF-80 (test de charge), GF-85 (répétition générale).
