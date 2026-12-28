#!/usr/bin/env bash
# Contrôle les fichiers de la supervision sans cluster : la configuration de Prometheus,
# les alertes et leurs cas d'essai, puis chaque requête du tableau de bord de Grafana. La
# CI le lance dans chaque PR.
#
#   bash infra/monitoring/check-files.sh
#
# Codes de sortie : 0 si tout va bien ; EXIT_PRECHECK_REFUSED (infra/startup-checks.sh)
# quand un outil manque ; sinon, 1 ou le code de l'outil qui a trouvé l'erreur.
set -euo pipefail

cd "$(dirname "$0")/../.."
# shellcheck source=../startup-checks.sh
source infra/startup-checks.sh

chart=infra/monitoring
alerts_file="$chart/prometheus/alerts.yml"
dashboard_file="$chart/grafana/goodfood-dashboard.json"

container=""
work_dir=""

remove_own_files() {
  if [ -n "$container" ]; then
    # --volumes : l'image de Prometheus déclare un volume, que Docker garderait.
    docker rm --force --volumes "$container" >/dev/null
  fi
  rm -rf "$work_dir"
}

# promtool vient de l'image que le chart installe : les deux ont toujours la même version.
read_prometheus_image() {
  helm template "$chart" --show-only templates/prometheus.yaml |
    sed -n 's/^ *image: //p' | tr -d '\r'
}

# Une règle par requête du tableau, au nom de son panneau : promtool relit ainsi leur
# écriture, et nomme le panneau en faute. Il ne connaît pas $__rate_interval, une variable
# de Grafana. Le JSON est aussi du YAML.
write_dashboard_queries_as_rules() {
  jq '{groups: [{name: "dashboard", rules: [
        .panels[] | .id as $panel | .targets[]
        | {record: "panel_\($panel)_\(.refId)", expr: (.expr | gsub("\\$__rate_interval"; "1m"))}
      ]}]}' "$dashboard_file" >"$work_dir/dashboard-queries.yml"
}

# Une alerte renommée laisserait sinon sa tuile sur « OK » pour toujours.
require_one_tile_per_alert() {
  local alerts tiles
  alerts="$(sed -n 's/^ *- alert: *//p' "$alerts_file" | tr -d '\r' | sort)"
  tiles="$(jq -r '.panels[].targets[].expr | scan("ALERTS\\{alertname=\"([^\"]+)\"")[]' "$dashboard_file" |
    tr -d '\r' | sort)"
  if [ "$alerts" != "$tiles" ]; then
    printf '%s\n' "Chaque alerte doit avoir une tuile, et une seule, avec le même nom." \
      "Dans $alerts_file :" "$alerts" "Dans $dashboard_file :" "$tiles" >&2
    exit 1
  fi
}

# Grafana ignore sans le dire un délai absent de sa liste : la page resterait figée.
require_refresh_delay_in_list() {
  if ! jq -e '.refresh as $delay | .timepicker.refresh_intervals | index($delay)' "$dashboard_file" >/dev/null; then
    echo "$dashboard_file : le délai de « refresh » doit aussi être dans « timepicker.refresh_intervals »." >&2
    exit 1
  fi
}

# Aucun dossier n'est monté, et `docker cp` part du dossier à copier : aucun argument ne
# commence par « / », que Git Bash changerait. Les fichiers entrent dans le dossier de
# travail de l'image, qui s'appelle « prometheus ». --user 0 : ils gardent les droits du
# poste, et le compte de l'image ne pourrait pas les lire.
run_promtool() {
  container="$(docker create --user 0 --network none --entrypoint sh "$(read_prometheus_image)" -c '
    promtool check config --syntax-only prometheus.yml &&
      promtool check rules alerts.yml dashboard-queries.yml &&
      promtool test rules alerts-test.yml')"
  (cd "$work_dir" && docker cp --quiet . "$container:prometheus")
  docker start --attach "$container"
}

require_tools infra/minikube/README.md helm jq docker

trap remove_own_files EXIT
work_dir="$(mktemp -d)"
cp "$chart"/prometheus/*.yml "$work_dir"
write_dashboard_queries_as_rules
require_one_tile_per_alert
require_refresh_delay_in_list
run_promtool
echo "Fichiers de la supervision : tout est bon."
