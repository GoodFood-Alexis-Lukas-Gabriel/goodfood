# Minikube : le cluster de GoodFood sur son poste

`start-cluster.sh` démarre un cluster Kubernetes sur son PC, et `deploy-goodfood.sh` y installe les
services, pour les tester. Les postes de l'équipe et la CD lancent ces mêmes scripts : mêmes versions,
mêmes addons (décision D-11 du [livret](../../docs/livret-scrum.md)).

Les valeurs (versions, CPU, mémoire, noms) ne sont écrites que dans
[`cluster-settings.sh`](cluster-settings.sh). Plus bas, `<profil>` est la valeur de
`GOODFOOD_MINIKUBE_PROFILE`, `<namespace>` celle de `GOODFOOD_NAMESPACE`, et `<release>` celle de
`GOODFOOD_RELEASE`. `start-cluster.sh` affiche à la fin les commandes avec le vrai nom du profil.

## Prérequis

- Docker, avec assez de mémoire pour le cluster et une marge : le script dit combien. Docker Desktop
  n'a par défaut que la moitié de la mémoire du PC (« Si le script s'arrête » montre comment lui en
  donner plus) ;
- `jq` ;
- `openssl`, pour déployer : il tire au hasard les mots de passe et la clé de Keycloak. Git pour Windows
  l'apporte, macOS a LibreSSL sous le même nom, et sous Linux il vient avec les paquets du système ;
- `curl`, pour appeler GoodFood depuis un terminal : Git pour Windows et macOS l'ont déjà ;
- minikube, à la version exacte de `cluster-settings.sh` : le script refuse les autres ;
- pour déployer ensuite, Helm, à la version exacte du même fichier. `kubectl` n'est pas nécessaire :
  les scripts prennent celui de minikube (« Se servir du cluster »).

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
demande à `metrics-server` une mesure toutes les 15 secondes, puis attend qu'il réponde. Le cluster est
prêt quand il affiche la charge du nœud (`kubectl top nodes`). Le premier démarrage télécharge environ
900 Mo.

Pour d'autres CPU ou une autre mémoire (en Mio), les donner devant la commande. Par exemple, sur un PC
plus petit :

```bash
GOODFOOD_MINIKUBE_CPUS=2 GOODFOOD_MINIKUBE_MEMORY_MIB=4096 bash infra/minikube/start-cluster.sh
```

Dans PowerShell, les écrire avant la commande, une par ligne : `$env:GOODFOOD_MINIKUBE_MEMORY_MIB = 4096`.

La mémoire par défaut suffit aussi avec la [supervision](../monitoring/README.md) : pendant le pic de midi,
le cluster monte à 3 750 Mio, sans la Saga ni Delivery, qui en prendraient 1 280 de plus avec leurs bases.

Un cluster garde les CPU et la mémoire de sa création : redonner les mêmes valeurs à chaque
démarrage, ou les écrire avec `export` dans son `~/.bashrc`.

## Déployer

Une fois le cluster démarré :

```bash
bash infra/minikube/deploy-goodfood.sh
```

Le script installe les bases, RabbitMQ et Redis ([`infra/data/`](../data/README.md)), puis tous les services
de la branche qui ont un chart dans `infra/helm/charts/`. Il attend qu'ils soient prêts, et que ceux qui se
servent de RabbitMQ lisent leur file (une minute au plus). Il affiche enfin les images installées et d'où
elles viennent, puis la commande qui [ouvre GoodFood](#ouvrir-goodfood). Le relancer met le cluster à
jour : les données, les messages et les mots de passe restent.

Au premier lancement, il tire aussi au hasard les trois Secrets de Keycloak, le serveur de connexion : le
compte de sa console, le mot de passe des comptes de démonstration et la clé qui signe les jetons. Les
lire, s'en servir, les changer : [`infra/keycloak/`](../keycloak/README.md).

Pour voir ce que fait GoodFood, installer ensuite Prometheus et Grafana :
[`infra/monitoring/`](../monitoring/README.md).

### Le jeton GitHub, au premier lancement

Nos images sont privées. Dans un cluster neuf, le script demande donc un compte GitHub de l'équipe et un
jeton. Pour le créer :

1. Sur GitHub, dans son compte : *Settings → Developer settings → Personal access tokens → Tokens
   (classic)*, puis *Generate new token → Generate new token (classic)*.
2. Cocher `read:packages`, rien d'autre, et choisir une date de fin.
3. Le coller dans le terminal quand le script le demande. Il ne s'affiche pas. Dans la fenêtre de Git
   Bash, coller par un clic droit puis *Paste*, ou par Maj+Inser : Ctrl+V n'y colle rien.

Ne pas l'écrire devant la commande : il resterait dans l'historique du terminal. Le cluster le garde
dans son Secret `ghcr-pull`, et le script ne le redemande plus. Pour en changer, par exemple quand il a
expiré, effacer ce Secret, puis relancer le script :

```bash
minikube kubectl -p <profil> -- --context <profil> -n <namespace> delete secret ghcr-pull
```

### Essayer sa branche

Sans option, chaque service prend l'image que la CD a publiée pour le dernier commit de `dev` contenu
dans la branche. Pour faire tourner un service écrit ou modifié sur la branche, demander au script de
le construire :

```bash
bash infra/minikube/deploy-goodfood.sh --build order-service
```

- Plusieurs services : un `--build` pour chacun.
- Une option de Helm se met après, par exemple `--set order-service.replicaCount=2`. Elle ne vaut que
  pour ce lancement.
- Pour revenir à l'image de `dev`, relancer sans `--build`.
- Chaque `--build` laisse une image sur le poste et une dans le cluster. Pour faire de la place, les
  retirer toutes, puis relancer le script : les pods tournent toujours, mais ne pourraient plus
  redémarrer sans leur image.

  ```bash
  docker image ls --format '{{.Repository}}:{{.Tag}}' 'localhost/goodfood/*' | xargs docker image rm
  minikube image ls -p <profil> | grep '^localhost/goodfood/' | xargs minikube image rm -p <profil>
  ```

**Le cluster suit la branche.** Un service qu'elle n'a pas est retiré ; le disque et le mot de passe de
sa base restent. Les tables et les files, elles, ne reviennent pas en arrière :

- une base garde les migrations de la dernière branche essayée. Avant de revenir à `dev`,
  [la vider](../data/README.md#vider-une-base), puis relancer le script, qui recrée les tables ;
- une file reste, avec les réglages de la branche qui l'a créée. Si une autre branche les change,
  RabbitMQ refuse le service (`precondition_failed`). Si une autre branche ne lit plus cette file, le
  script s'arrête sur elle, « Toujours aucun lecteur … ». [Plus bas](#rabbitmq-refuse-un-service), quoi
  faire dans les deux cas.

### Envoyer de vrais e-mails

Par défaut, Notification Service n'envoie rien : elle écrit une ligne dans son journal. Pour de vrais e-mails, il
faut un compte Mailjet, avec une adresse qui envoie validée chez lui
([recherche](../../docs/recherches/mailjet-emails.md#offre-gratuite)). La première fois, taper ses clés et les deux
adresses, puis déployer. Sous macOS, taper d'abord `bash`, puis coller les lignes une par une : son terminal ne lit pas
`read -p` de la même façon.

```bash
# read -s : ce qui est tapé ne s'affiche pas. Les clés ne vont ni dans Git ni dans l'historique du terminal.
read -rsp 'Clé API : ' MAILJET_API_KEY; echo
read -rsp 'Clé secrète : ' MAILJET_API_SECRET; echo
read -rp 'Adresse qui envoie : ' MAILJET_SENDER
read -rp 'Adresse de démonstration : ' MAILJET_DEMO_RECIPIENT
export MAILJET_API_KEY MAILJET_API_SECRET MAILJET_SENDER MAILJET_DEMO_RECIPIENT
bash infra/minikube/deploy-goodfood.sh --set notification-service.email.provider=mailjet
```

Chaque commande passée envoie alors un e-mail, et un second une fois livrée, toujours à l'adresse de démonstration
(décision D-47 du [livret](../../docs/livret-scrum.md)).

- **Les fois suivantes**, la dernière ligne suffit : le cluster garde les quatre valeurs dans son Secret
  `notification-mailjet`.
- **Revenir au simulateur** : relancer le script sans l'option. Donc, pour garder les vrais e-mails, la redonner à
  chaque lancement, même pour essayer un autre service.
- **Changer une clé ou une adresse** : effacer ce Secret, refaire les commandes du dessus, puis relancer le pod, qui
  ne lit ses réglages qu'à son démarrage :

  ```bash
  minikube kubectl -p <profil> -- --context <profil> -n <namespace> delete secret notification-mailjet
  # ici, les commandes du dessus
  minikube kubectl -p <profil> -- --context <profil> -n <namespace> rollout restart deployment/<release>-notification-service
  ```

### Payer avec Stripe

Par défaut, Payment répond avec un Mock, sans appeler Stripe. Pour passer par Stripe, en mode test seulement, il faut
la clé secrète de test de son propre sandbox et la [Stripe CLI](https://docs.stripe.com/stripe-cli). La première fois,
taper la clé, puis déployer. Sous macOS, taper d'abord `bash`, puis coller les lignes une par une, comme pour Mailjet.

```bash
# read -s : ce qui est tapé ne s'affiche pas. La clé ne va ni dans Git ni dans l'historique du terminal.
read -rsp 'Clé secrète de test : ' STRIPE_API_KEY; echo
export STRIPE_API_KEY
STRIPE_WEBHOOK_SECRET="$(stripe listen --print-secret)"; export STRIPE_WEBHOOK_SECRET
bash infra/minikube/deploy-goodfood.sh --set payment-service.payment.provider=stripe
```

- **Recevoir les webhooks** : une fois [GoodFood ouvert](#ouvrir-goodfood) dans un autre terminal, lancer dans celui-ci
  la commande `stripe listen` du [README de Payment](../../services/payment-service/README.md#webhooks-stripe), avec
  `--forward-to http://localhost:8080/payments/webhooks/stripe`. Elle affiche le secret `whsec_…` : pas de capture
  d'écran, le dépôt est public. Sans elle, les paiements passent quand même : le webhook ne débloque qu'un paiement
  resté en attente.
- **Les fois suivantes** : pour payer, la dernière ligne suffit, car le cluster garde les deux valeurs dans son Secret
  `payment-stripe`. Pour les webhooks, un terminal neuf n'a plus la clé : refaire `read` et
  `export STRIPE_API_KEY`, puis `stripe listen`. Son secret reste le même d'un lancement à l'autre
  ([doc de Stripe](https://docs.stripe.com/cli/listen)).
- **Revenir au Mock** : relancer le script sans l'option. Donc, pour garder Stripe, la redonner à chaque lancement, même
  pour essayer un autre service.
- **Changer une valeur, ou de sandbox** : effacer ce Secret, refaire toutes les commandes du dessus, puis relancer le
  pod. Sans ce dernier geste, Payment garde les anciennes valeurs. Un autre sandbox a aussi un autre secret de webhook :
  avec l'ancien, Payment répond `400`.

  ```bash
  minikube kubectl -p <profil> -- --context <profil> -n <namespace> delete secret payment-stripe
  # ici, les commandes du dessus
  minikube kubectl -p <profil> -- --context <profil> -n <namespace> rollout restart deployment/<release>-payment-service
  ```

- **Refus alors qu'on ne veut pas de Stripe** : `STRIPE_API_KEY` est restée dans le terminal, par exemple après les tests
  de Payment. La retirer : `unset STRIPE_API_KEY STRIPE_WEBHOOK_SECRET`.

### Éteindre Notification

```bash
bash infra/minikube/deploy-goodfood.sh --set notification-service.enabled=false
```

C'est un bonus : les commandes passent sans elle. Sa file reste dans RabbitMQ, et garde leurs messages. Relancer le
script sans l'option la rallume : elle traite alors ceux qui attendaient. Pour qu'ils partent en vrais e-mails, redonner
`--set notification-service.email.provider=mailjet` : sinon, le simulateur les traite et rien ne part.

### Si le déploiement échoue

Un refus finit par « Rien n'a été modifié. » et dit quoi faire. Après un échec, le script affiche les
pods, les derniers événements d'alerte et les journaux des pods qui ne sont pas prêts. Se guider sur
l'état des pods, pas sur la phrase de Helm : « context deadline exceeded » s'affiche pour un service en
panne comme pour un téléchargement trop long.

| Affiché | Cause | À faire |
|---|---|---|
| Un pod `…-migrate-…` en `Error` | Une migration a raté : aucun service n'a été mis à jour. | Lire son journal. |
| Un autre pod en `CrashLoopBackOff` ou en `Error`, ou `Running` mais `0/1` | Ce service ne démarre pas ; les autres tournent. | Lire son journal. Relancer n'y change rien. |
| Un pod en `CreateContainerConfigError`, avec « secret "…" not found » | Le service lit un Secret que rien ne crée : une étape de son ajout manque. Pour `notification-mailjet`, ce sont les valeurs de Mailjet ; pour `payment-stripe`, celles de Stripe. | Donner ces valeurs : [Mailjet](#envoyer-de-vrais-e-mails) ou [Stripe](#payer-avec-stripe). Pour un autre, ajouter sa base, son compte RabbitMQ ou son autre Secret ([étapes 2 à 4](../../docs/ci-cd.md#ajouter-un-service-au-cluster)), puis relancer. |
| `ErrImagePull` ou `ImagePullBackOff`, avec « 403 Forbidden », « unauthorized » ou « denied » | Le jeton est faux ou expiré, ou l'organisation refuse les jetons classiques. Le script ne le redemande pas tout seul. | [Changer le jeton](#le-jeton-github-au-premier-lancement). |
| `ErrImagePull` ou `ImagePullBackOff`, avec « not found » | La CD n'a pas publié d'image pour ce commit. | Attendre la fin de la CD. Si elle a échoué, prendre un commit de `dev` dont la CD est verte : `GOODFOOD_IMAGE_TAG=sha-<commit> bash infra/minikube/deploy-goodfood.sh`. |
| Un pod encore en `ContainerCreating`, sans erreur d'image | Le téléchargement est trop long. | Relancer. |
| « Insufficient cpu » | Les pods demandent plus de CPU que le cluster n'en a. C'est le cas à craindre dans la CD, dont la machine n'a que 4 CPU, et 2 si le dépôt redevient privé. | Baisser la demande du service dans [`values-cd.yaml`](../helm/values-cd.yaml). |
| « another operation … is in progress » | Une installation a été coupée. | Trouver laquelle : `helm list --pending --kube-context <profil> -n <namespace>`. L'effacer : `helm uninstall <nom> --kube-context <profil> -n <namespace>`. Puis relancer : les données et les mots de passe restent. |
| « password authentication failed » | Le Secret d'une base a été recréé, mais son disque a gardé l'ancien mot de passe. | [Redonner à la base le mot de passe de son Secret](../data/README.md#redonner-à-une-base-le-mot-de-passe-de-son-secret). Rien n'est perdu. |
| Le pod `rabbitmq-0` en `CrashLoopBackOff` ou en `Error` | Un droit est mal écrit. Dans son journal, « Failed to set permissions for user … » nomme le compte. | Corriger `rabbitmq.accounts` dans [`infra/data/values.yaml`](../data/values.yaml), puis relancer. |
| Le pod de Keycloak en `CrashLoopBackOff`, en `Error` ou jamais prêt, avec « Failed to update database », « Duplicate resource error » ou, en dernière ligne, « Updating database » | Il a été arrêté pendant son tout premier démarrage, par exemple avec le cluster : sa base n'est créée qu'à moitié. | Supprimer ce pod : un neuf repart d'une base vide. `minikube kubectl -p <profil> -- --context <profil> -n <namespace> delete pod -l app.kubernetes.io/name=keycloak`. Puis relancer. |
| « Toujours aucun lecteur … » | Les services sont prêts, mais personne ne lit la file nommée, ou le service nommé n'en a créé aucune. | Voir dessous. |

#### RabbitMQ refuse un service

Order, Payment, Delivery et la Saga se disent prêts dès que leur base répond, même quand RabbitMQ les refuse.
Notification, elle, reste alors le plus souvent à `0/1` ou redémarre sans fin ; si ses files existaient déjà, elle peut
aussi avoir l'air saine. La raison est dans le
journal de RabbitMQ, plus claire que dans celui du service. Le script la montre quand une file reste sans
lecteur. Pour la chercher à un autre moment, par exemple quand un service ne publie rien :

```bash
minikube kubectl -p <profil> -- --context <profil> -n <namespace> logs rabbitmq-0 |
  grep -iE 'access_refused|precondition_failed|login refused|Failed to set permissions'
```

| Dans le journal | Cause | À faire |
|---|---|---|
| `access_refused` | Il manque un droit. La ligne nomme le compte, et la file ou l'échange. | Compléter `rabbitmq.accounts` dans [`infra/data/values.yaml`](../data/values.yaml), puis relancer. |
| `login refused` | Le Secret du compte a été recréé, et le service garde l'ancien mot de passe. | Recréer ses pods : `minikube kubectl -p <profil> -- --context <profil> -n <namespace> rollout restart deployment/<release>-<service>`. |
| `precondition_failed` | La file existe déjà avec d'autres réglages, ceux d'une autre branche. | La supprimer [dans la console](../data/README.md#ouvrir-la-console-de-rabbitmq), ses messages avec elle : le service la recrée. |
| Aucun refus, et la file nommée n'est plus dans le code du service | Elle vient d'une autre branche. | La supprimer aussi dans la console, puis relancer. |
| Aucun refus, dans les autres cas | Le service a un autre problème. | Lire son journal. |

« Successfully changed password for user » s'affiche à chaque démarrage de RabbitMQ : ce n'est pas une
panne.

## Ouvrir GoodFood

GoodFood n'a qu'une porte d'entrée, la gateway : elle donne accès au site, aux services et à la page de connexion.
Le script affiche à la fin la commande qui l'ouvre sur ce PC. La lancer, et garder le terminal ouvert :

```bash
minikube tunnel -p <profil> --bind-address localhost
```

Elle passe par `ssh` : Git Bash et macOS l'ont déjà, sous Linux c'est le client OpenSSH.

GoodFood répond alors sur `http://localhost:8080`, depuis ce PC seulement : cette adresse, dans un navigateur, ouvre
le [site client](../../apps/customer-web/README.md). Pour vérifier que la gateway est là :

```bash
curl -i http://localhost:8080/orders/1
```

Elle répond `401` : cette adresse demande un jeton.

- **Le port 8080 du PC doit être libre avant de lancer la commande.** Un autre port ne marche pas : cette
  adresse est écrite dans chaque jeton, et la gateway refuse un jeton qui en porte une autre.
- **Ouvrir `localhost`, pas `127.0.0.1`.** Avec la seconde, le site s'affiche, mais la connexion et les commandes
  sont refusées : ce n'est pas l'adresse publique.
- **« Tunnel successfully started » ne prouve rien.** Quand le port est déjà pris, minikube l'affiche quand
  même, l'autre programme répond, et le tunnel ne s'ouvre pas une fois le port libéré : il faut le relancer.
  Seul le `curl` dit que GoodFood répond.
- **Plus rien ne répond ?** Relancer la commande, par exemple après `minikube stop` puis un nouveau
  démarrage. Ce n'est plus la peine quand un pod de la gateway est recréé.
- **Ce qui a été essayé** (26/12/2026) : ouvert en IPv4 et IPv6, sans mot de passe, le tunnel sert les deux
  copies de la gateway et reste ouvert quand un pod est supprimé. Essayé sous Linux seulement ; Windows et
  macOS restent à essayer.
- **`<pending>` dans la colonne `EXTERNAL-IP`** du Service `spring-cloud-gateway` : c'est normal tant que le
  tunnel n'est pas ouvert.
- **Se connecter** : les comptes et leur mot de passe sont dans
  [`infra/keycloak/`](../keycloak/README.md#les-comptes-de-démonstration).
- **Depuis un téléphone Android** branché en USB (essayé le 30/12/2026 avec un téléphone simulé seulement) : lancer aussi
  `adb reverse tcp:8080 tcp:8080`. Sur le téléphone, `http://localhost:8080` mène alors à ce PC.

## Voir les copies s'ajouter

Kubernetes ajoute des copies de Catalog et de la gateway quand leur processeur monte, puis les retire (décision
D-50 du [livret](../../docs/livret-scrum.md)). Le seuil et les nombres de copies sont sous `autoscaling`, dans le
`values.yaml` de [chaque chart](../helm/charts). Pour le voir, une commande par terminal :

```bash
kubectl get hpa -n <namespace> --watch
kubectl get pods -n <namespace> --watch
```

Puis, dans un troisième, le [test de charge](../../tests/performance/README.md), qui joue le pic de midi :

```bash
bash tests/performance/run-lunch-peak.sh
```

- **`TARGETS`** compare le processeur utilisé au seuil, tous les deux en pourcentage de ce que les pods
  demandent, et **`REPLICAS`** donne le nombre de copies. `<unknown>` : la première mesure n'est pas arrivée.
- **Une copie n'arrive pas tout de suite** : le processeur est mesuré toutes les 15 secondes, puis la copie
  doit démarrer. Au pic, la 2e gateway et le 2e Catalog sont prêts en une trentaine de secondes au plus,
  parfois juste avant. Un 3e Catalog peut suivre, après 30 à 90 secondes (essais du 26 au 28/12/2026). Elles repartent
  après deux minutes de calme au moins.
- **À quoi cela ressemble** : la sortie de `kubectl` avant, pendant et après le pic, et les courbes, sont dans
  [`docs/captures/autoscaling/`](../../docs/captures/autoscaling). Les fichiers `…-with-cache` sont ceux d'aujourd'hui,
  avec le cache de Catalog ; les autres datent d'avant lui.
- **Une nouvelle copie ne reçoit que des connexions neuves** : un outil de charge doit rouvrir les siennes,
  sinon la 2e gateway ne reçoit rien. Le test de charge le fait.

## Se servir du cluster

- **`kubectl` et Helm** visent ce cluster dès que le script a fini. Pour y revenir depuis un autre
  cluster : `kubectl config use-context <profil>`.
- **`minikube`** vise un autre profil par défaut : ajouter `-p <profil>` à chaque commande, ou lancer
  une fois `minikube profile <profil>`.
- **`kubectl` absent, trop ancien ou trop récent** : écrire `minikube kubectl -p <profil> --` à la
  place de `kubectl`. Il doit être à une version mineure près de celle du cluster
  ([règle de Kubernetes](https://kubernetes.io/releases/version-skew-policy/#kubectl)).
- **Ouvrir un seul service, sans la gateway**, par exemple pour chercher une panne : l'adresse du cluster
  (`minikube ip`) ne répond pas avec Docker Desktop ni avec Docker rootless. Passer par l'une de ces deux
  commandes, et garder le terminal ouvert :

  ```bash
  minikube service <release>-<service> -n <namespace> --url -p <profil>
  kubectl port-forward -n <namespace> svc/<release>-<service> 8180:8080
  ```

  La première affiche l'adresse à ouvrir. La seconde ouvre `http://localhost:8180`, et laisse le port 8080
  du PC à la gateway.
- **Voir les files et les messages** : [la console de RabbitMQ](../data/README.md#ouvrir-la-console-de-rabbitmq).
- **Arrêter** le cluster, en gardant ses données : `minikube stop -p <profil>`.
- **Effacer** le cluster et ses données : `minikube delete -p <profil>`.

## Les Secrets du cluster

Aucun n'est dans Git : `deploy-goodfood.sh`, « le script » ci-dessous, ou un chart les crée dans le cluster. Ils y
restent d'un lancement à l'autre.

| Secret | Créé par | Lu par | Le changer |
|---|---|---|---|
| `ghcr-pull` | Le script, avec le jeton tapé | Tous les pods | [Le jeton GitHub](#le-jeton-github-au-premier-lancement) |
| `keycloak-admin`, `keycloak-demo-users`, `keycloak-signing-key` | Le script, au hasard | Keycloak | [La clé et les mots de passe de Keycloak](../keycloak/README.md#la-clé-qui-signe-les-jetons) |
| `catalog-db`, `order-db`, `payment-db`, `saga-db` | Le chart `infra/data`, au hasard | La base, son service et son `Job` de migration | [Changer le mot de passe d'une base](#changer-le-mot-de-passe-dune-base) |
| `delivery-mongodb` | Le chart `infra/data`, au hasard | La base et Delivery | Repartir d'un cluster neuf : `minikube delete -p <profil>`, puis le script. L'effacer seul ne suffit pas : [la base garde l'ancien mot de passe](../data/README.md#mongodb) |
| `order-rabbitmq`, `payment-rabbitmq`, `delivery-rabbitmq`, `notification-rabbitmq`, `saga-rabbitmq` | Le chart `infra/data`, au hasard | Leur service | [Changer un compte RabbitMQ](#changer-un-compte-rabbitmq) |
| `rabbitmq-admin` | Le chart `infra/data`, au hasard | Une personne, pour la console | [Les étapes 1 et 2](#changer-un-compte-rabbitmq) |
| `rabbitmq-definitions` | Le chart `infra/data`, refait à chaque installation | RabbitMQ | Jamais à la main : il se déduit des comptes |
| `catalog-redis` | Le chart `infra/data`, au hasard | Redis et Catalog | [Changer le mot de passe de Redis](#changer-le-mot-de-passe-de-redis) |
| `grafana-admin` | Le chart `infra/monitoring`, au hasard | Grafana, et une personne pour l'ouvrir | L'effacer, puis relancer [le script](../monitoring/README.md#installer) |
| `notification-mailjet`, facultatif | Le script, avec les quatre valeurs données | Notification Service, avec `mailjet` | [Envoyer de vrais e-mails](#envoyer-de-vrais-e-mails) |
| `payment-stripe`, facultatif | Le script, avec les deux valeurs données | Payment, avec `stripe` | [Payer avec Stripe](#payer-avec-stripe) |

Un Secret n'est pas chiffré dans le cluster : qui peut y lancer `kubectl` peut le lire
([doc de Kubernetes](https://kubernetes.io/docs/concepts/configuration/secret/)).

### Changer un compte RabbitMQ

Pour Order, Payment, Delivery et la Saga, quatre étapes. Avec Order pour exemple, et les mêmes options que d'habitude
à chaque lancement du script :

1. Effacer le Secret du compte :

   ```bash
   minikube kubectl -p <profil> -- --context <profil> -n <namespace> delete secret order-rabbitmq
   ```

2. Relancer le script : `bash infra/minikube/deploy-goodfood.sh`. **Il s'arrête en erreur, c'est attendu** : RabbitMQ a
   redémarré avec le nouveau mot de passe, et le pod du service garde l'ancien. Le script affiche « Toujours aucun
   lecteur … » après 60 secondes. S'il finit bien, le pod a déjà été recréé avec le nouveau mot de passe : c'est
   terminé.
3. Recréer les pods du service :

   ```bash
   minikube kubectl -p <profil> -- --context <profil> -n <namespace> rollout restart deployment/<release>-order-service
   ```

4. Relancer le script : cette fois, il finit bien.

Pour les deux autres comptes, les étapes 1 et 2 suffisent, sans erreur :

- `rabbitmq-admin` : aucun service ne s'en sert ;
- `notification-rabbitmq` : quand RabbitMQ refuse Notification, Kubernetes relance son conteneur, qui lit alors le
  nouveau mot de passe.

### Changer le mot de passe d'une base

Avec la base de Catalog pour exemple, et les mêmes options que d'habitude à chaque lancement du script :

1. Effacer son Secret :

   ```bash
   minikube kubectl -p <profil> -- --context <profil> -n <namespace> delete secret catalog-db
   ```

2. Relancer le script : `bash infra/minikube/deploy-goodfood.sh`. Il s'arrête en erreur, c'est attendu : la base garde
   l'ancien mot de passe et refuse la migration.
3. Coller les lignes de [Avant de lancer les commandes suivantes](../data/README.md#avant-de-lancer-les-commandes-suivantes),
   puis suivre [Redonner à une base le mot de passe de son Secret](../data/README.md#redonner-à-une-base-le-mot-de-passe-de-son-secret).
   Les données restent.

### Changer le mot de passe de Redis

1. Effacer son Secret :

   ```bash
   minikube kubectl -p <profil> -- --context <profil> -n <namespace> delete secret catalog-redis
   ```

2. Relancer le script, avec les mêmes options que d'habitude : `bash infra/minikube/deploy-goodfood.sh`. Il finit bien,
   et Redis redémarre avec le nouveau mot de passe. Catalog garde l'ancien et répond sans Redis. Le script ne le signale
   pas, mais le journal de Catalog le dit : « Cache backend read failure ».
3. Recréer les pods de Catalog :

   ```bash
   minikube kubectl -p <profil> -- --context <profil> -n <namespace> rollout restart deployment/<release>-catalog-service
   ```

Pour changer un délai (`redis.clientOptions`, dans [`infra/data/values.yaml`](../data/values.yaml)), les étapes 2 et 3
suffisent.

### Si un secret a fuité

Risque DEV-1 de la [stratégie de tests](../../docs/test-strategy.md#35-développement-et-livraison).

1. **Prévenir l'équipe.** Le dépôt est public : un secret poussé est connu de tous, même sur une branche pas fusionnée.
2. **Le couper d'abord chez celui qui l'a donné** : [Stripe](https://docs.stripe.com/keys#rolling-keys), avec une
   expiration immédiate, [Mailjet](https://app.mailjet.com/account/apikeys), ou GitHub, en effaçant le jeton. Les anciens
   commits restent lisibles sur GitHub, quoi qu'on fasse ensuite.
3. **Le changer dans le cluster**, avec le [tableau](#les-secrets-du-cluster). Pour un secret de la CI :
   [ci-cd](../../docs/ci-cd.md#1-secrets-et-variables-settings--secrets-and-variables--actions) §1.
4. **Le retirer de Git**, selon l'endroit :
   - **Branche pas fusionnée** : un commit qui retire la clé ne suffit pas, car l'ancien la garde, visible de tous.
     Réécrire ses commits, puis `git push --force-with-lease`. Ou créer une branche neuve depuis `dev`, y remettre les
     changements sans la clé ni les anciens commits, ouvrir une autre PR, et effacer l'ancienne branche.
   - **Déjà dans `dev` ou `main`** : ne pas réécrire, car le force-push y est refusé et des copies existent. Retirer la
     clé dans une PR. Si Gitleaks la signale, ajouter dans la même PR son empreinte et sa raison dans
     [`.gitleaksignore`](../../.gitleaksignore), sinon le contrôle `secrets` reste rouge sur toutes les PR.

## Si le script s'arrête

Pour `start-cluster.sh`. Les échecs de l'autre script sont dans « Si le déploiement échoue ».

| Message | À faire |
|---|---|
| « Introuvable dans le PATH » ou « minikube … trouvé, … attendu » | Installer l'outil ou la version demandée (« Prérequis »), puis rouvrir le terminal. |
| Un message de WSL, comme « execvpe(/bin/bash) failed », ou un outil « Introuvable » alors qu'il est installé | Sous Windows, c'est le `bash` de WSL qui a répondu : passer dans Git Bash (« Démarrer »). |
| « … : un nombre entier est attendu » | Donner la mémoire en Mio, sans unité : `8192`, pas `8g`. |
| « Docker ne répond pas » | Démarrer Docker Desktop. Sous Linux, voir « Prérequis ». |
| « Mémoire libre : … » | Fermer des programmes, ou demander moins de mémoire (« Démarrer »). |
| « Docker n'a que … Mio en tout » | Demander moins de mémoire, ou en donner plus à Docker, qui n'a par défaut que la moitié de celle du PC (voir dessous). |
| « minikube juge le profil … invalide » | Vu après un démarrage raté : lancer la commande `minikube delete` affichée, puis recommencer. |
| « Le profil … existe avec d'autres réglages » | Redonner les CPU et la mémoire du cluster, ou l'effacer. Le script n'efface jamais rien lui-même. |
| « metrics-server ne mesure pas toutes les … » | Le cluster tourne, mais sans ce réglage : relancer le script. Si le message revient, lancer la commande affichée, qui montre ce que `metrics-server` attend. |

Donner à Docker un peu plus que la mémoire demandée par le script (10 Go dans cet exemple) :

- sous Windows avec WSL 2, le cas courant : écrire ces deux lignes dans `%UserProfile%\.wslconfig`,
  lancer `wsl --shutdown`, puis redémarrer Docker Desktop
  ([doc de Microsoft](https://learn.microsoft.com/fr-fr/windows/wsl/wsl-config)) ;

  ```ini
  [wsl2]
  memory=10GB
  ```

- sinon : réglages de Docker Desktop, *Resources*.

Les deux scripts rendent 0 quand tout est prêt. Leurs codes à eux sont les constantes `EXIT_*`, en tête de
[`startup-checks.sh`](../startup-checks.sh), pour un refus, et de [`start-cluster.sh`](start-cluster.sh).
Tout autre code vient de minikube, de Docker, de Helm, d'une file sans lecteur ou d'une erreur imprévue :
le message est juste au-dessus.

## Limites

- Sous Windows, `start-cluster.sh` a été essayé avec un Docker installé dans WSL 2, sur une machine de
  GitHub (22/12/2026). Il ne l'a pas encore été avec Docker Desktop, ni sur un PC de l'équipe.
- `deploy-goodfood.sh` n'a été essayé que sous Linux, avec des images construites sur le poste
  (23/12/2026). Ni Git Bash, ni le téléchargement de nos images avec un vrai jeton ne l'ont été.
- La mémoire libre n'est mesurée que sous Linux. Ailleurs, le script ne vérifie que la mémoire
  totale de Docker.
- Les CPU et la mémoire demandés sont des plafonds que Docker applique au cluster. Kubernetes, lui,
  croit avoir toute la machine (`kubectl describe node`) : il ne refuse pas un pod de trop. Si les
  pods dépassent la mémoire du cluster, le système en arrête un (pas essayé).
- Sur un PC à 4 CPU logiques, des copies ajoutées sous la charge peuvent rester `Pending` : à leur maximum,
  les services demandent plus de 4 CPU en tout (calculé, pas essayé).
- `metrics-server` ne mesure que toutes les 15 secondes, le minimum qu'il conseille : `kubectl top` montre
  donc un état un peu passé.
- Les NetworkPolicy sont appliquées (essayé le 22/12/2026), même si la doc de minikube dit le
  contraire de kindnet, le réseau de ce cluster.
- Les versions et les réglages sont les mêmes partout, mais quelques détails changent d'un poste à
  l'autre, comme l'adresse du cluster ou le swap
  ([liste](../../docs/recherches/minikube-bootstrap.md#différences-qui-restent-entre-les-postes)).

## Changer une version, écrire un autre script

Une version se change seulement dans `cluster-settings.sh` ; la CI et la CD la lisent au même endroit.

Un script qui vise ce cluster (déploiement, secrets, supervision, HPA) charge ce fichier et lit ses
variables, au lieu d'écrire le nom du profil ou une version :

```bash
source infra/minikube/cluster-settings.sh
minikube -p "$GOODFOOD_MINIKUBE_PROFILE" status
```
