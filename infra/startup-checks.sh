# shellcheck shell=bash
#
# Contrôles de départ communs aux scripts qui démarrent quelque chose : un script
# qui les charge refuse de démarrer, avec une raison, avant d'avoir changé quoi que
# ce soit.
#
# Fichier chargé avec `source`, jamais lancé. Le chargent : start-cluster.sh et
# deploy-goodfood.sh, dans infra/minikube/, start-jenkins.sh, dans infra/jenkins/,
# print-demo-token.sh, dans infra/keycloak/, install-monitoring.sh et check-files.sh,
# dans infra/monitoring/, et run-lunch-peak.sh, dans tests/performance/.
#
# cluster_kubectl et require_cluster_answering visent le cluster : charger aussi
# infra/minikube/cluster-settings.sh avant de les appeler.

EXIT_PRECHECK_REFUSED=3 # un contrôle refuse le démarrage ; rien n'a été modifié

# Marge laissée au système en plus de la mémoire demandée : celle que minikube
# conseille de garder sur la mémoire totale (minikube v1.39.0,
# cmd/minikube/cmd/start.go#validateRequestedMemorySize). require_free_memory
# l'applique à la mémoire libre et refuse de démarrer en dessous (décision 4 de
# GF-64, ligne « Cluster Minikube » de docs/consignes-et-decisions.md) : quand une
# machine Linux manque de mémoire, le noyau tue des programmes, Docker compris.
MEMORY_MARGIN_MIB=1024

# Tous les refus passent par ici : un refus dit sa raison et ne change rien.
# Ne pas l'appeler dans un `$(…)` : exit n'y quitterait que le sous-shell.
refuse_start() {
  printf '%s\n' "$1" "Rien n'a été modifié." >&2
  exit "$EXIT_PRECHECK_REFUSED"
}

# require_whole_number <nom de la variable> <valeur>
# Avec « 8g », un calcul de Bash échoue, et Bash passe à la commande suivante même
# sous `set -e` : le contrôle qui fait ce calcul serait sauté. Il lit aussi en base 8
# un nombre qui commence par zéro.
require_whole_number() {
  case "$2" in
    "" | 0* | *[!0-9]*) refuse_start "$1=$2 : un nombre entier est attendu, sans unité ni zéro devant." ;;
  esac
}

# require_tools <README qui dit comment les installer> <outil>...
require_tools() {
  local readme_file="$1" missing_tools="" tool
  shift
  for tool in "$@"; do
    if ! command -v "$tool" >/dev/null; then
      missing_tools="$missing_tools $tool"
    fi
  done
  if [ -n "$missing_tools" ]; then
    refuse_start "Introuvable dans le PATH :$missing_tools. Voir « Prérequis » dans $readme_file."
  fi
}

# require_pinned_version <outil> <version trouvée> <version attendue> \
#   <fichier de réglages> <page de téléchargement>
require_pinned_version() {
  local tool="$1" found_version="$2" expected_version="$3" settings_file="$4" download_page="$5"
  if [ "$found_version" != "$expected_version" ]; then
    refuse_start "$tool $found_version trouvé, $expected_version attendu ($settings_file).
Installer $expected_version : $download_page"
  fi
}

# require_docker_answering <README qui dit comment l'installer>
# Garde la mémoire totale de Docker, en octets, dans docker_memory_bytes :
# require_free_memory la compare à la demande. La valeur sert dans un calcul,
# donc une réponse vide ou qui n'est pas un nombre entier vaut aussi un refus.
require_docker_answering() {
  local readme_file="$1"
  local docker_refusal="Docker ne répond pas pour ton utilisateur. Voir « Prérequis » dans $readme_file."
  if ! docker_memory_bytes="$(docker info --format '{{.MemTotal}}')"; then
    refuse_start "$docker_refusal"
  fi
  case "$docker_memory_bytes" in
    "" | *[!0-9]*) refuse_start "$docker_refusal" ;;
  esac
}

# Nomme le contexte et le namespace : un script ne dépend pas du contexte courant de
# kubectl. `minikube kubectl -p` choisit la version de kubectl et n'ajoute que
# --cluster (minikube v1.39.0, cmd/minikube/cmd/kubectl.go).
cluster_kubectl() {
  minikube kubectl -p "$GOODFOOD_MINIKUBE_PROFILE" -- \
    --context "$GOODFOOD_MINIKUBE_PROFILE" --namespace "$GOODFOOD_NAMESPACE" "$@"
}

require_cluster_answering() {
  if ! cluster_kubectl get nodes >/dev/null; then
    refuse_start "Le cluster $GOODFOOD_MINIKUBE_PROFILE ne répond pas. Le démarrer : bash infra/minikube/start-cluster.sh"
  fi
}

# require_free_memory <Mio demandés> [<autre sortie, ajoutée à la fin du refus>]
# Refuse quand la mémoire libre, ou celle de Docker, ne couvre pas la demande plus
# MEMORY_MARGIN_MIB. À appeler après require_docker_answering, qui remplit
# docker_memory_bytes.
require_free_memory() {
  local requested_memory_mib="$1" other_way_out="${2:-}"
  local required_memory_mib=$((requested_memory_mib + MEMORY_MARGIN_MIB))

  # MemAvailable (en Kio) se lit sous Linux. macOS n'a pas de /proc/meminfo, et
  # le runtime de Git Bash n'y écrit pas MemAvailable
  # (msys2-runtime, winsup/cygwin/fhandler/proc.cc#format_proc_meminfo).
  local available_memory_kib="" field value
  if [ -r /proc/meminfo ]; then
    while read -r field value _; do
      if [ "$field" = "MemAvailable:" ]; then
        available_memory_kib="$value"
        break
      fi
    done </proc/meminfo
  fi
  if [ -z "$available_memory_kib" ]; then
    echo "Mémoire libre non mesurée sur ce système."
  else
    local available_memory_mib=$((available_memory_kib / 1024))
    if [ "$available_memory_mib" -lt "$required_memory_mib" ]; then
      refuse_start "Mémoire libre : $available_memory_mib Mio, pour $required_memory_mib demandés ($requested_memory_mib, plus $MEMORY_MARGIN_MIB de marge pour le système).
Libérer de la mémoire$other_way_out"
    fi
    echo "Mémoire libre : $available_memory_mib Mio, pour $required_memory_mib demandés avec la marge."
  fi

  # Docker Desktop fait tourner Docker dans une machine virtuelle qui n'a, par
  # défaut, que la moitié de la mémoire du PC. Sous Windows avec WSL 2, cette
  # limite ne se règle pas dans Docker Desktop, mais dans .wslconfig
  # (docs.docker.com/desktop/settings-and-maintenance/settings, « Resources » ;
  # learn.microsoft.com/windows/wsl/wsl-config, clé memory).
  local docker_memory_mib=$((docker_memory_bytes / 1024 / 1024))
  if [ "$docker_memory_mib" -lt "$required_memory_mib" ]; then
    refuse_start "Docker n'a que $docker_memory_mib Mio en tout, pour $required_memory_mib demandés avec la marge.
Donner plus de mémoire à Docker (réglages de Docker Desktop ; sous Windows avec WSL 2, clé memory de .wslconfig)$other_way_out"
  fi
}
