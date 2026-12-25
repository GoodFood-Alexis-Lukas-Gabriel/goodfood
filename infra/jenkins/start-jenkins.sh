#!/usr/bin/env bash
# Démarre Jenkins sur ce PC, avec un second Docker pour ses builds (compose.yaml),
# attend qu'il réponde, puis affiche son adresse, son compte et son mot de passe.
# Jenkins construit les commits du clone où se trouve ce script : rien à pousser.
#
#   bash infra/jenkins/start-jenkins.sh [--offline]
#
# --offline : démarrer sans réseau. L'image de Jenkins n'est pas reconstruite, et
# Trivy et NuGet ne cherchent plus rien en ligne. Se prépare la veille (« Sans
# réseau » dans README.md).
#
# Le relancer change le mot de passe et garde l'historique des builds.
#
# Les contrôles de départ passent tous avant le premier changement. Un refus sort
# avec le code EXIT_PRECHECK_REFUSED, défini dans infra/startup-checks.sh. Un
# démarrage raté sort avec le code 1 et dit comment arrêter ce qui reste allumé.
set -euo pipefail

# Les chemins partent de la racine du dépôt.
cd "$(dirname "$0")/../.."
compose_file=infra/jenkins/compose.yaml
readme_file=infra/jenkins/README.md
# shellcheck source=../startup-checks.sh
source infra/startup-checks.sh

build_option=--build
case "$*" in
  "") ;;
  --offline)
    build_option=--no-build
    export TRIVY_SKIP_DB_UPDATE=true NUGET_AUDIT=false
    ;;
  *) refuse_start "Option inconnue : $*. La seule est --offline." ;;
esac

# Compose est un greffon de Docker, pas un programme du PATH : require_tools ne peut
# pas dire qu'il manque.
require_docker_compose() {
  if ! docker compose version >/dev/null; then
    refuse_start "La commande « docker compose » ne marche pas. Voir « Prérequis » dans $readme_file."
  fi
}

# Jenkins construit dev, et ne voit que les branches locales du clone.
require_local_dev_branch() {
  if ! git rev-parse --verify --quiet refs/heads/dev >/dev/null; then
    refuse_start "Pas de branche dev dans ce clone, alors que Jenkins la construit.
La créer : git fetch origin dev:dev"
  fi
}

# Demande la somme des plafonds de mémoire (mem_limit) de compose.yaml.
# Sauté si Jenkins tourne déjà : il a déjà sa mémoire.
# Lit compose_config, rempli par la lecture unique en bas du script.
require_jenkins_memory() {
  local running_container memory_limits_mib
  running_container="$(docker compose -f "$compose_file" ps --quiet --status running jenkins)"
  if [ -n "$running_container" ]; then
    echo "Mémoire libre non vérifiée : Jenkins tourne déjà."
    return
  fi
  # tr : sous Git Bash, un jq.exe natif finit ses lignes par CRLF.
  memory_limits_mib="$(jq '[.services[].mem_limit | tonumber] | add / 1024 / 1024' \
    <<<"$compose_config" | tr -d '\r')"
  require_free_memory "$memory_limits_mib"
}

require_tools "$readme_file" docker git jq
require_docker_compose
require_docker_answering "$readme_file"
require_local_dev_branch

# Le .git du clone principal, même lancé depuis un dossier de `git worktree`.
REPO_GIT_DIR="$(git rev-parse --path-format=absolute --git-common-dir)"
export REPO_GIT_DIR
compose_config="$(docker compose -f "$compose_file" config --format json)"
require_jenkins_memory

project_name="$(jq -r .name <<<"$compose_config" | tr -d '\r')"
stop_command="docker compose -p $project_name down"

JENKINS_ADMIN_PASSWORD="$(head -c 24 /dev/urandom | base64 | tr -dc 'A-Za-z0-9')"
export JENKINS_ADMIN_PASSWORD
# --force-recreate : Compose ne voit pas qu'un secret a changé, et garderait un
# Jenkins déjà démarré avec l'ancien mot de passe.
if ! docker compose -f "$compose_file" up --detach --wait --force-recreate "$build_option"; then
  printf '%s\n' \
    "" \
    "Jenkins n'a pas fini de démarrer. Voir « Si le script s'arrête » dans $readme_file." \
    "Des conteneurs peuvent rester allumés. Les arrêter : $stop_command" >&2
  exit 1
fi

jenkins_address="$(docker compose -f "$compose_file" port jenkins 8080)"
printf '%s\n' \
  "" \
  "Jenkins est prêt : http://$jenkins_address" \
  "Compte : admin" \
  "Mot de passe : $JENKINS_ADMIN_PASSWORD" \
  "" \
  "L'arrêter après usage, car un paquet piégé dans un build peut atteindre ton compte sur ce PC : $stop_command"
