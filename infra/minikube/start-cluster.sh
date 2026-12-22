#!/usr/bin/env bash
# Démarre le cluster Minikube de GoodFood avec les réglages figés du fichier
# chargé plus bas (versions, ressources, addons), puis attend que metrics-server
# mesure les nœuds (kubectl top nodes). Les postes de l'équipe et la CD lancent
# ce même script.
#
# Avant de démarrer, il vérifie, sans rien changer :
#   - que minikube, jq et docker sont installés, et que minikube a la version figée ;
#   - que Docker répond pour ton utilisateur ;
#   - qu'un profil du même nom a les mêmes réglages (le script n'efface jamais rien) ;
#   - que la mémoire libre couvre la mémoire demandée plus une marge (mesurée sous
#     Linux seulement).
# Un refus sort avec le code EXIT_PRECHECK_REFUSED, défini plus bas.
#
# Une machine plus petite garde les réglages et donne ses CPU et sa mémoire par
# l'environnement :
#   GOODFOOD_MINIKUBE_CPUS=2 GOODFOOD_MINIKUBE_MEMORY_MIB=4096 bash <ce script>
#
# Chaque commande qui vise le cluster nomme son profil : -p pour minikube,
# --context pour kubectl. Le script ne dépend donc pas du contexte courant de
# kubectl. Seules trois lectures, qui ne visent aucun cluster, ne le nomment
# pas : la version de minikube, la liste des profils et le contexte courant.
# Le script ne change pas le profil actif de minikube. C'est `minikube start`
# qui bascule le contexte courant de kubectl sur ce cluster ; la fin du script
# l'affiche.
set -euo pipefail

settings_file="$(dirname "$0")/cluster-settings.sh"
readme_file="$(dirname "$0")/README.md"
# shellcheck source=cluster-settings.sh
source "$settings_file"

# Marge laissée au système en plus de la mémoire demandée : celle que minikube
# conseille de garder sur la mémoire totale (minikube v1.39.0,
# cmd/minikube/cmd/start.go#validateRequestedMemorySize). Le script l'applique à
# la mémoire libre et refuse de démarrer en dessous (décision 4 de GF-64, ligne
# « Cluster Minikube » de docs/consignes-et-decisions.md) : quand une machine
# Linux manque de mémoire, le noyau tue des programmes, Docker compris.
MEMORY_MARGIN_MIB=1024

# Délai d'attente des métriques : celui que minikube s'accorde pour --wait
# (--wait-timeout, 6 min, cmd/minikube/cmd/start_flags.go).
METRICS_TIMEOUT_SECONDS=360
# Pause entre deux essais : la période de la sonde de disponibilité de l'addon
# (deploy/addons/metrics-server/metrics-server-deployment.yaml.tmpl).
METRICS_POLL_SECONDS=10

# Codes de sortie propres au script. D'après le code de minikube v1.39.0,
# `minikube start` ne rend que 1, 2 ou un code à partir de 10, et 3 à 7 sont
# réservés à `minikube status`, que le script ne lance pas
# (pkg/minikube/reason/exitcodes.go) : ces deux codes ne se confondent pas avec
# les siens.
EXIT_PRECHECK_REFUSED=3 # un contrôle refuse le démarrage ; rien n'a été modifié
EXIT_METRICS_MISSING=4  # le cluster tourne, mais metrics-server n'a pas répondu à temps

# Règle pour les erreurs : avant `minikube start`, chaque contrôle est testé
# (dans un if) et son échec passe par refuse_start, donc rend
# EXIT_PRECHECK_REFUSED. Une variable locale se déclare sur une ligne à part :
# `local x="$(…)"` cacherait le code de la commande. Seuls `minikube start` et la
# limite de CPU posée juste après tournent sans test : sous set -e, leur code
# devient celui du script.

# Tous les refus passent par ici : un refus dit sa raison et ne change rien.
# Ne pas l'appeler dans un `$(…)` : exit n'y quitterait que le sous-shell.
refuse_start() {
  printf '%s\n' "$1" "Rien n'a été modifié." >&2
  exit "$EXIT_PRECHECK_REFUSED"
}

# kubectl n'est pas demandé : le script passe par `minikube kubectl`, qui prend
# un kubectl de la version du cluster.
require_tools() {
  local missing_tools="" tool
  for tool in minikube jq docker; do
    if ! command -v "$tool" >/dev/null; then
      missing_tools="$missing_tools $tool"
    fi
  done
  if [ -n "$missing_tools" ]; then
    refuse_start "Introuvable dans le PATH :$missing_tools. Voir « Prérequis » dans $readme_file."
  fi
}

require_pinned_minikube() {
  local expected_version="v$GOODFOOD_MINIKUBE_VERSION"
  local found_version
  if ! found_version="$(minikube version --short)"; then
    refuse_start "minikube ne donne pas sa version (minikube version --short)."
  fi
  if [ "$found_version" != "$expected_version" ]; then
    refuse_start "minikube $found_version trouvé, $expected_version attendu ($settings_file).
Installer $expected_version : https://github.com/kubernetes/minikube/releases/tag/$expected_version"
  fi
}

# Garde la mémoire totale de Docker, en octets, dans docker_memory_bytes :
# require_free_memory la compare à la demande. La valeur sert dans un calcul,
# donc une réponse vide ou qui n'est pas un nombre entier vaut aussi un refus.
require_docker_answering() {
  local docker_refusal="Docker ne répond pas pour ton utilisateur. Voir « Prérequis » dans $readme_file."
  if ! docker_memory_bytes="$(docker info --format '{{.MemTotal}}')"; then
    refuse_start "$docker_refusal"
  fi
  case "$docker_memory_bytes" in
    "" | *[!0-9]*) refuse_start "$docker_refusal" ;;
  esac
}

# minikube garde les CPU et la mémoire d'un cluster existant, avec un simple
# avertissement (cmd/minikube/cmd/start_flags.go#updateExistingConfigFromFlags) :
# sans cette comparaison, la fin du script annoncerait des réglages que le
# cluster n'a pas. Un profil du même nom avec d'autres réglages est donc refusé.
# Rien n'est effacé, car la recette garde ses données (DEV-5 de
# docs/test-strategy.md).
# La version de Kubernetes n'est pas comparée : minikube monte lui-même un
# cluster existant et refuse de le descendre. Le driver l'est, même si minikube
# refuse aussi d'en changer : le refus vient ainsi du script, avec les mêmes
# sorties que pour les autres réglages.
# Lit existing_profiles, rempli par la lecture unique en bas du script.
require_matching_profile() {
  local profile_kind
  if ! profile_kind="$(jq -r --arg name "$GOODFOOD_MINIKUBE_PROFILE" '
      if any(.invalid[]; .Name == $name) then "invalid"
      elif any(.valid[]; .Name == $name) then "valid"
      else "absent" end' <<<"$existing_profiles")"; then
    refuse_start "Réponse illisible de « minikube profile list -o json »."
  fi
  # Sous Git Bash, un jq.exe natif finit ses lignes par CRLF (option --binary de
  # `man jq`) : le retour chariot fausserait les comparaisons qui suivent.
  profile_kind="${profile_kind%$'\r'}"
  if [ "$profile_kind" = "absent" ]; then
    return
  fi

  local delete_command="minikube delete -p $GOODFOOD_MINIKUBE_PROFILE"
  if [ "$profile_kind" = "invalid" ]; then
    refuse_start "minikube juge le profil $GOODFOOD_MINIKUBE_PROFILE invalide. Pour repartir de zéro,
effacer le profil, ce qui efface le cluster et ses données : $delete_command
puis relancer : bash $0"
  fi

  # Les champs portent les noms de Go : la configuration n'a pas de balises JSON
  # (pkg/minikube/config/types.go).
  local mismatches
  if ! mismatches="$(jq -r \
      --arg name "$GOODFOOD_MINIKUBE_PROFILE" \
      --arg driver "$GOODFOOD_MINIKUBE_DRIVER" \
      --arg cpus "$GOODFOOD_MINIKUBE_CPUS" \
      --arg memory "$GOODFOOD_MINIKUBE_MEMORY_MIB" \
      --arg runtime "$GOODFOOD_MINIKUBE_CONTAINER_RUNTIME" \
      --arg cni "$GOODFOOD_MINIKUBE_CNI" '
      .valid[] | select(.Name == $name) | .Config as $cluster
      | {setting: "driver", cluster: $cluster.Driver, requested: $driver},
        {setting: "CPU", cluster: $cluster.CPUs, requested: $cpus},
        {setting: "mémoire (Mio)", cluster: $cluster.Memory, requested: $memory},
        {setting: "runtime", cluster: $cluster.KubernetesConfig.ContainerRuntime, requested: $runtime},
        {setting: "CNI", cluster: $cluster.KubernetesConfig.CNI, requested: $cni}
      | select((.cluster | tostring) != .requested)
      | "  \(.setting) : \(.cluster) dans le cluster, \(.requested) demandé"' <<<"$existing_profiles")"; then
    refuse_start "Réponse illisible de « minikube profile list -o json »."
  fi
  if [ -n "$mismatches" ]; then
    refuse_start "Le profil $GOODFOOD_MINIKUBE_PROFILE existe avec d'autres réglages que $settings_file :
$mismatches
Deux sorties :
  - effacer le profil, ce qui efface le cluster et ses données : $delete_command
  - relancer avec les valeurs du cluster, possible pour les CPU et la mémoire seulement :
    GOODFOOD_MINIKUBE_CPUS=<CPU du cluster> GOODFOOD_MINIKUBE_MEMORY_MIB=<Mio du cluster> bash $0"
  fi
}

# Décision 4 de GF-64 (voir MEMORY_MARGIN_MIB) : refuser quand la mémoire libre
# ne couvre pas la demande plus MEMORY_MARGIN_MIB. minikube ne regarde que des
# mémoires totales : il refuse une demande plus grande que celle de Docker, mais
# sans marge et sans dire où en donner plus à Docker
# (cmd/minikube/cmd/start_flags.go#getMemorySize).
# Sauté pour un cluster qui tourne déjà : il a déjà sa mémoire.
# Lit existing_profiles, rempli par la lecture unique en bas du script.
require_free_memory() {
  local profile_status
  if ! profile_status="$(jq -r --arg name "$GOODFOOD_MINIKUBE_PROFILE" \
      '.valid[] | select(.Name == $name) | .Status | ascii_downcase' <<<"$existing_profiles")"; then
    refuse_start "Réponse illisible de « minikube profile list -o json »."
  fi
  profile_status="${profile_status%$'\r'}" # retour chariot d'un jq.exe natif : voir require_matching_profile
  # minikube nomme « OK » un cluster qui tourne, ou « Running », l'ancien nom,
  # quand le journal d'événements du profil ne se lit pas
  # (pkg/minikube/cluster/status.go#GetState).
  local cluster_already_running=false
  case "$profile_status" in
    ok | running) cluster_already_running=true ;;
  esac
  if [ "$cluster_already_running" = true ]; then
    echo "Mémoire libre non vérifiée : le cluster $GOODFOOD_MINIKUBE_PROFILE tourne déjà."
    return
  fi

  local required_memory_mib=$((GOODFOOD_MINIKUBE_MEMORY_MIB + MEMORY_MARGIN_MIB))
  # Relancer avec moins de mémoire ne vaut que sans profil de ce nom : un profil
  # existant garde la sienne, et require_matching_profile refuserait l'écart.
  local or_relaunch_with_less_memory=""
  if [ -z "$profile_status" ]; then
    or_relaunch_with_less_memory=", ou relancer avec moins : GOODFOOD_MINIKUBE_MEMORY_MIB=<Mio> bash $0"
  fi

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
      refuse_start "Mémoire libre : $available_memory_mib Mio, pour $required_memory_mib demandés ($GOODFOOD_MINIKUBE_MEMORY_MIB, plus $MEMORY_MARGIN_MIB de marge pour le système).
Libérer de la mémoire$or_relaunch_with_less_memory"
    fi
    echo "Mémoire libre : $available_memory_mib Mio, pour $required_memory_mib demandés avec la marge."
  fi

  # Docker Desktop fait tourner Docker dans une machine virtuelle qui n'a, par
  # défaut, que la moitié de la mémoire du PC. Sous Windows avec WSL 2, cette
  # limite ne se règle pas dans Docker Desktop, mais dans .wslconfig
  # (docs.docker.com/desktop/settings-and-maintenance/settings, « Resources » ;
  # learn.microsoft.com/windows/wsl/wsl-config, clé memory).
  # docker_memory_bytes vient de require_docker_answering.
  local docker_memory_mib=$((docker_memory_bytes / 1024 / 1024))
  if [ "$docker_memory_mib" -lt "$required_memory_mib" ]; then
    refuse_start "Docker n'a que $docker_memory_mib Mio en tout, pour $required_memory_mib demandés avec la marge.
Donner plus de mémoire à Docker (réglages de Docker Desktop ; sous Windows avec WSL 2, clé memory de .wslconfig)$or_relaunch_with_less_memory"
  fi
}

# Lancé sans test (voir la règle pour les erreurs).
# --addons active aussi l'addon sur un cluster existant ; --interactive=false,
# car la CD n'a personne pour répondre. --delete-on-failure=false, parce que le
# script n'efface jamais rien : minikube lit aussi cette option dans
# MINIKUBE_DELETE_ON_FAILURE et, quand elle vaut true, efface le cluster dont le
# démarrage échoue (cmd/minikube/cmd/start.go#maybeDeleteAndRetry). Une option
# passée ici l'emporte sur l'environnement (ordre de priorité de viper, que
# minikube utilise : README de spf13/viper).
start_cluster() {
  minikube start -p "$GOODFOOD_MINIKUBE_PROFILE" \
    --driver="$GOODFOOD_MINIKUBE_DRIVER" \
    --container-runtime="$GOODFOOD_MINIKUBE_CONTAINER_RUNTIME" \
    --kubernetes-version="$GOODFOOD_MINIKUBE_KUBERNETES_VERSION" \
    --cni="$GOODFOOD_MINIKUBE_CNI" \
    --cpus="$GOODFOOD_MINIKUBE_CPUS" \
    --memory="$GOODFOOD_MINIKUBE_MEMORY_MIB" \
    --addons="$GOODFOOD_MINIKUBE_ADDONS" \
    --wait=all \
    --interactive=false \
    --delete-on-failure=false
}

# Sous Linux avec cgroup v2, minikube ne transmet pas --cpus à Docker : il ne
# cherche que les fichiers de cgroup v1 (minikube v1.39.0,
# pkg/drivers/kic/oci/oci.go#CreateContainerNode). Le cluster pourrait alors
# prendre tous les CPU de la machine. Le script pose donc la limite lui-même, sur
# le conteneur du cluster, qui porte le nom du profil. Quand elle y est déjà, la
# commande ne change rien.
limit_cluster_cpus() {
  docker update --cpus="$GOODFOOD_MINIKUBE_CPUS" "$GOODFOOD_MINIKUBE_PROFILE" >/dev/null
}

# `minikube start --wait=all` rend la main avant que metrics-server soit prêt,
# et la preuve demandée par GF-64 est `kubectl top nodes` : on l'essaie jusqu'au
# délai, mesuré par la variable SECONDS de bash, puis le script sort avec
# EXIT_METRICS_MISSING. Garde la dernière sortie dans top_nodes_output, pour
# print_summary.
wait_for_metrics() {
  local deadline=$((SECONDS + METRICS_TIMEOUT_SECONDS))
  while true; do
    echo "Attente des métriques de metrics-server (kubectl top nodes)..."
    if top_nodes_output="$(minikube kubectl -p "$GOODFOOD_MINIKUBE_PROFILE" -- \
        top nodes --context "$GOODFOOD_MINIKUBE_PROFILE" 2>&1)"; then
      return
    fi
    if [ "$SECONDS" -ge "$deadline" ]; then
      printf '%s\n' "$top_nodes_output" \
        "metrics-server n'a pas répondu en $METRICS_TIMEOUT_SECONDS s. Ses journaux :" \
        "  minikube kubectl -p $GOODFOOD_MINIKUBE_PROFILE -- logs -n kube-system deployment/metrics-server --context $GOODFOOD_MINIKUBE_PROFILE" >&2
      exit "$EXIT_METRICS_MISSING"
    fi
    sleep "$METRICS_POLL_SECONDS"
  done
}

print_summary() {
  local current_context
  current_context="$(minikube kubectl -p "$GOODFOOD_MINIKUBE_PROFILE" -- config current-context || echo inconnu)"
  printf '%s\n' \
    "" \
    "Cluster $GOODFOOD_MINIKUBE_PROFILE prêt, avec les réglages de $settings_file :" \
    "  minikube v$GOODFOOD_MINIKUBE_VERSION, Kubernetes $GOODFOOD_MINIKUBE_KUBERNETES_VERSION, driver $GOODFOOD_MINIKUBE_DRIVER, runtime $GOODFOOD_MINIKUBE_CONTAINER_RUNTIME, CNI $GOODFOOD_MINIKUBE_CNI" \
    "  $GOODFOOD_MINIKUBE_CPUS CPU, $GOODFOOD_MINIKUBE_MEMORY_MIB Mio de mémoire, addons : $GOODFOOD_MINIKUBE_ADDONS" \
    "" \
    "$top_nodes_output" \
    "" \
    "Contexte courant de kubectl : $current_context" \
    "Pour viser ce cluster avec minikube : ajouter -p $GOODFOOD_MINIKUBE_PROFILE à chaque commande, ou lancer une fois « minikube profile $GOODFOOD_MINIKUBE_PROFILE »." \
    "Arrêter le cluster (garde les données) : minikube stop -p $GOODFOOD_MINIKUBE_PROFILE" \
    "Effacer le cluster (perd les données) : minikube delete -p $GOODFOOD_MINIKUBE_PROFILE"
}

require_tools
require_pinned_minikube
require_docker_answering
# Une seule lecture, gardée dans existing_profiles : la commande interroge l'état
# de chaque profil. Sans profil, elle rend deux listes vides.
if ! existing_profiles="$(minikube profile list -o json)"; then
  refuse_start "minikube ne donne pas la liste de ses profils (minikube profile list -o json)."
fi
require_matching_profile
require_free_memory
start_cluster
limit_cluster_cpus
wait_for_metrics
print_summary
