# shellcheck shell=bash
#
# Contrôles de départ communs aux scripts d'infra/ : un script qui les charge
# refuse de démarrer, avec une raison, avant d'avoir changé quoi que ce soit.
#
# Fichier chargé avec `source`, jamais lancé. Le chargent : start-cluster.sh et
# deploy-goodfood.sh, dans infra/minikube/, et le script à venir de GF-98.

EXIT_PRECHECK_REFUSED=3 # un contrôle refuse le démarrage ; rien n'a été modifié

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
