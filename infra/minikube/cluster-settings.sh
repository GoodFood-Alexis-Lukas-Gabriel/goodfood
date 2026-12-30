# shellcheck shell=bash disable=SC2034 # les variables sont lues par les fichiers qui chargent celui-ci
#
# Réglages figés du cluster Minikube de GoodFood : versions, ressources et addons
# (décision D-11 de docs/livret-scrum.md). Les postes de l'équipe et la CD
# démarrent ainsi le même cluster.
#
# Fichier chargé avec `source`, jamais lancé. Le chargent : les scripts de ce
# dossier, ceux de la supervision (infra/monitoring/), le test de charge
# (tests/performance/run-lunch-peak.sh), les deux tests de parcours complet
# (run.sh et run-site.sh, dans tests/end-to-end/), celui des pannes provoquées
# (tests/resilience/run-failures.sh), le script du jeton de démonstration
# (infra/keycloak/print-demo-token.sh), et les jobs charts de la CI et
# deploy-minikube de la CD. Ne recopier aucune de ces valeurs ailleurs : charger ce
# fichier.
#
# Seuls les CPU et la mémoire dépendent de la machine (la CD n'en donne que
# 2 CPU). Une valeur déjà donnée dans l'environnement passe avant celle
# d'ici, sans modifier ce fichier :
#   GOODFOOD_MINIKUBE_CPUS=2 GOODFOOD_MINIKUBE_MEMORY_MIB=4096
# Les versions, le driver, le runtime, le CNI et les addons restent les mêmes
# partout.
#
# Pourquoi le préfixe GOODFOOD_ : minikube lit toute variable MINIKUBE_<option>
# comme une de ses options (minikube v1.39.0, cmd/minikube/cmd/root.go#setupViper) ;
# MINIKUBE_CPUS réglerait minikube lui-même.

# Nom du profil minikube et du contexte kubectl : le même mot que le namespace et
# la release ci-dessous. Il diffère du profil par défaut de minikube, « minikube »
# (pkg/minikube/constants/constants.go#DefaultClusterName) : un cluster déjà lancé
# par un simple `minikube start`, comme dans les TP du cours
# (docs/recherches/kubernetes.md), n'est pas touché.
GOODFOOD_MINIKUBE_PROFILE=goodfood

# Où GoodFood s'installe dans ce cluster : un namespace, et deux releases Helm, une
# pour les services, une pour les bases, RabbitMQ et Redis. Le nom de la première
# entre dans l'adresse de chaque service : infra/helm/values.yaml le répète (dette
# DL-32 de docs/livret-scrum.md).
GOODFOOD_NAMESPACE=goodfood
GOODFOOD_RELEASE=goodfood
GOODFOOD_DATA_RELEASE=goodfood-data

# La supervision, dans le même namespace, a sa propre release, installée par un autre
# script (infra/monitoring/install-monitoring.sh) : en panne, elle n'empêche pas
# GoodFood de s'installer.
GOODFOOD_MONITORING_RELEASE=goodfood-monitoring

# Service de la gateway, la seule porte d'entrée de GoodFood. Son chart écrit ce nom
# lui aussi, sans la release devant
# (infra/helm/charts/spring-cloud-gateway/templates/service.yaml).
GOODFOOD_GATEWAY_SERVICE=spring-cloud-gateway

# Sans « v » : l'action setup-minikube de la CD l'ajoute elle-même
# (medyagh/setup-minikube, src/download.ts#getDownloadURL). C'est la version
# que la CD prenait le 20/12/2026.
GOODFOOD_MINIKUBE_VERSION=1.39.0

# Valeur par défaut de minikube 1.39.0
# (pkg/minikube/constants/constants.go#DefaultKubernetesVersion), écrite pour
# qu'une montée de minikube ne change pas Kubernetes sans qu'on le voie.
GOODFOOD_MINIKUBE_KUBERNETES_VERSION=v1.37.0

# Le driver que minikube choisissait seul dans la CD le 20/12/2026, et celui du
# cours (docs/recherches/kubernetes.md).
GOODFOOD_MINIKUBE_DRIVER=docker

# Valeur par défaut de minikube 1.39.0 (cmd/minikube/cmd/start.go#defaultRuntime),
# conseillée avec Docker rootless (site/content/en/docs/drivers/docker.md).
GOODFOOD_MINIKUBE_CONTAINER_RUNTIME=containerd

# Le choix de minikube 1.39.0 pour docker et containerd
# (pkg/minikube/cni/cni.go#chooseDefault), écrit pour la même raison que la
# version de Kubernetes.
GOODFOOD_MINIKUBE_CNI=kindnet

# Demandé par GF-64. Une liste séparée par des virgules, la forme qu'accepte
# `minikube start --addons` (cmd/minikube/cmd/start_flags.go).
GOODFOOD_MINIKUBE_ADDONS=metrics-server

# Durée entre deux mesures du processeur et de la mémoire, que lit le HPA : les copies
# arrivent plus vite au pic qu'avec les 60 s de l'addon de minikube. Metrics Server
# déconseille moins de 15 s, le rythme auquel le nœud calcule lui-même ces mesures (sa
# FAQ, « How often metrics are scraped? »).
GOODFOOD_METRICS_RESOLUTION=15s

# Valeur du cours (docs/recherches/kubernetes.md, docs/recherches/course-relevance.md).
GOODFOOD_MINIKUBE_CPUS="${GOODFOOD_MINIKUBE_CPUS:-4}"

# Assez petite pour un PC Windows de 16 Go, où Docker n'a par défaut qu'environ
# 7800 Mio (docs/recherches/minikube-bootstrap.md) : le script de démarrage veut
# cette valeur plus sa marge. Elle suffit aussi avec la supervision
# (docs/recherches/kubernetes-autoscaling.md, « Combien de copies »). Le cours prend
# 8192 (docs/recherches/course-relevance.md). C'est un plafond pour le conteneur du
# cluster (--memory de Docker), pas une réservation.
GOODFOOD_MINIKUBE_MEMORY_MIB="${GOODFOOD_MINIKUBE_MEMORY_MIB:-6144}"

# Version de Helm, sans « v » : l'action setup-helm de la CD l'ajoute elle-même
# (azure/setup-helm, src/run.ts#run). C'est celle que la CD a installée le
# 20/12/2026. Lue par la CI, la CD et deploy-goodfood.sh : Helm ne sert pas à
# démarrer le cluster.
GOODFOOD_HELM_VERSION=4.3.3
