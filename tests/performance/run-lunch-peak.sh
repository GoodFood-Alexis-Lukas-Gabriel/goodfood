#!/usr/bin/env bash
# Joue le pic de midi sur le GoodFood installé dans Minikube, et montre que rien n'échoue,
# que les réponses restent rapides, et que des copies de Catalog s'ajoutent, puis repartent.
# La charge est dans lunch-peak.js : k6 la joue dans un conteneur, à côté du cluster.
#
#   bash tests/performance/run-lunch-peak.sh [--short]
#
# --short joue la petite charge de la CD : rien ne doit échouer, mais ni les copies ni le
# temps de réponse ne comptent.
#
# Range dans tests/performance/results/, qui n'entre pas dans Git, à la place des fichiers
# de l'essai précédent :
#   report.html   les courbes de k6
#   summary.json  ses mesures
#   copies.txt    les copies prêtes de Catalog et de la gateway, relevées pendant l'essai
#
# Codes de sortie : 0 si tout va bien ; EXIT_PRECHECK_REFUSED (infra/startup-checks.sh)
# quand un contrôle de départ refuse ; EXIT_COPIES_NOT_SCALED et DOCKER_RUN_FAILED, plus
# bas ; sinon, celui de k6, 99 quand une requête ou un contrôle a échoué, ou quand les
# réponses sont trop lentes.
set -euo pipefail

cd "$(dirname "$0")/../.."
# shellcheck source=../../infra/minikube/cluster-settings.sh
source infra/minikube/cluster-settings.sh
# shellcheck source=../../infra/startup-checks.sh
source infra/startup-checks.sh

# Dependabot ne suit pas cette version : la monter à la main.
K6_IMAGE=grafana/k6:2.4.0
K6_PULL_ATTEMPTS=3
K6_PULL_PAUSE_SECONDS=5
K6_CONTAINER="goodfood-lunch-peak-$$"
K6_CPUS=1
K6_MEMORY=1g
DASHBOARD_PORT=5665

# Les deux services que Kubernetes copie quand le processeur monte (décision D-50).
CATALOG=catalog-service
GATEWAY=spring-cloud-gateway

COPIES_PERIOD_SECONDS=3
# Plus de deux fois le calme que Kubernetes attend avant de retirer une copie
# (autoscaling.scaleDownStabilizationSeconds, dans les charts de ces deux services).
CALM_TIMEOUT_SECONDS=300

EXIT_COPIES_NOT_SCALED=4 # aucune requête en échec, mais Catalog n'a pas gagné puis rendu de copie
DOCKER_RUN_FAILED=125    # code de `docker run` quand le conteneur n'a pas démarré

readme_file=infra/minikube/README.md
load_script=tests/performance/lunch-peak.js
results_dir=tests/performance/results
copies_file="$results_dir/copies.txt"

copies_recorder_pid=""

# read_deployment <chart> <expression jq>
# Lit la réponse gardée dans deployments : une seule lecture du cluster sert à tous les
# contrôles. Le `tr` : sous Git Bash, un jq.exe natif finit ses lignes par CRLF.
read_deployment() {
  jq -r --arg name "$GOODFOOD_RELEASE-$1" \
    ".items[] | select(.metadata.name == \$name) | $2" <<<"$deployments" | tr -d '\r'
}

# read_deployment_variable <chart> <variable d'environnement>
read_deployment_variable() {
  read_deployment "$1" ".spec.template.spec.containers[].env[]? | select(.name == \"$2\") | .value"
}

require_deployments() {
  local chart
  for chart in "$@"; do
    if [ -z "$(read_deployment "$chart" .metadata.name)" ]; then
      refuse_start "$chart n'est pas installé dans le cluster $GOODFOOD_MINIKUBE_PROFILE. L'installer : bash infra/minikube/deploy-goodfood.sh"
    fi
  done
}

# require_mock_provider <chart> <variable d'environnement>
# Seul le mot exact est accepté : une autre écriture pourrait choisir un vrai fournisseur.
require_mock_provider() {
  local chart="$1" variable="$2" provider
  provider="$(read_deployment_variable "$chart" "$variable")"
  if [ "$provider" != mock ]; then
    refuse_start "$chart tourne avec $variable=$provider. La charge n'accepte que « mock » : elle passe des centaines de commandes, qui appelleraient un vrai fournisseur.
Revenir au simulateur : bash infra/minikube/deploy-goodfood.sh, sans option"
  fi
}

# Arrêtée, Notification laisserait ses messages dans RabbitMQ, et enverrait tout à son
# retour, peut-être avec Mailjet.
require_running_notification() {
  if [ "$(read_deployment notification-service '.status.readyReplicas // 0')" -eq 0 ]; then
    refuse_start "notification-service n'a aucun pod prêt : ses messages attendraient dans RabbitMQ, et partiraient à son retour."
  fi
}

# Avec plusieurs copies au départ, l'essai ne montrerait pas qu'elles viennent de la charge.
require_single_catalog_copy() {
  local ready_copies
  ready_copies="$(read_deployment "$CATALOG" '.status.readyReplicas // 0')"
  if [ "$ready_copies" -gt 1 ]; then
    refuse_start "$CATALOG a déjà $ready_copies copies prêtes, et l'essai complet part d'une seule. Attendre quelques minutes sans charge, puis relancer."
  fi
}

# Un essai lancé pendant un autre effacerait ses fichiers, avant d'échouer sur le port.
require_no_other_load() {
  if [ -n "$(docker ps --quiet --filter "publish=$DASHBOARD_PORT")" ]; then
    refuse_start "Un conteneur tient déjà le port $DASHBOARD_PORT, sans doute un autre essai : attendre sa fin, ou l'arrêter."
  fi
}

require_k6_image() {
  local attempt=1
  until docker image inspect "$K6_IMAGE" >/dev/null 2>&1 || docker pull "$K6_IMAGE"; do
    if [ "$attempt" -ge "$K6_PULL_ATTEMPTS" ]; then
      refuse_start "L'image $K6_IMAGE ne se télécharge pas."
    fi
    attempt=$((attempt + 1))
    sleep "$K6_PULL_PAUSE_SECONDS"
  done
}

# Écrit une ligne : l'heure UTC, puis les copies prêtes de Catalog et de la gateway.
# N'écrit rien quand la lecture échoue. Kubernetes n'écrit pas readyReplicas quand aucune
# copie n'est prête.
record_copies() {
  local ready_copies
  ready_copies="$(cluster_kubectl get deployments --output=json |
    jq -r --arg catalog "$GOODFOOD_RELEASE-$CATALOG" --arg gateway "$GOODFOOD_RELEASE-$GATEWAY" '
      [.items[] | {key: .metadata.name, value: (.status.readyReplicas // 0)}] | from_entries
      | "\(.[$catalog]) \(.[$gateway])"' | tr -d '\r')" || return 1
  echo "$(date -u +%Y-%m-%dT%H:%M:%SZ) $ready_copies" >>"$copies_file"
}

# Une lecture manquée ne compte pas : la suivante vient quelques secondes après.
keep_recording_copies() {
  while true; do
    sleep "$COPIES_PERIOD_SECONDS"
    record_copies 2>/dev/null || true
  done
}

stop_own_processes() {
  if [ -n "$copies_recorder_pid" ]; then
    kill "$copies_recorder_pid" 2>/dev/null || true
  fi
  docker rm --force "$K6_CONTAINER" >/dev/null 2>&1 || true
}

# Le conteneur est sur le réseau Docker du cluster, qui porte le nom du profil : il joint le
# nœud sans tunnel. Aucun dossier n'est monté et aucun argument ne commence par « / » : Git
# Bash en changerait le chemin. Le script entre par l'entrée standard, et les fichiers
# sortent avec `docker cp`.
play_load() {
  local load="$1" dashboard_period="$2"
  DEMO_PASSWORD="$demo_password" docker run --interactive --name "$K6_CONTAINER" \
    --network "$GOODFOOD_MINIKUBE_PROFILE" --publish "127.0.0.1:$DASHBOARD_PORT:$DASHBOARD_PORT" \
    --cpus "$K6_CPUS" --memory "$K6_MEMORY" \
    --env LOAD="$load" --env PUBLIC_URL="$public_url" --env WEB_ORIGIN="$web_origin" \
    --env NODE_ADDRESS="$node_address" --env DEMO_PASSWORD \
    --env K6_WEB_DASHBOARD=true --env K6_WEB_DASHBOARD_HOST=0.0.0.0 \
    --env K6_WEB_DASHBOARD_PORT="$DASHBOARD_PORT" --env K6_WEB_DASHBOARD_PERIOD="$dashboard_period" \
    --env K6_WEB_DASHBOARD_EXPORT=report.html \
    "$K6_IMAGE" run --quiet --no-usage-report - <"$load_script"
}

save_k6_files() {
  local file
  for file in report.html summary.json; do
    docker cp --quiet "$K6_CONTAINER:home/k6/$file" "$results_dir/$file" ||
      echo "k6 n'a pas écrit $file." >&2
  done
}

# Les copies prêtes au dernier relevé, sans l'heure : Catalog, puis la gateway.
last_ready_copies() {
  tail -n 1 "$copies_file" | cut -d ' ' -f 2-
}

wait_for_single_copies() {
  local deadline=$((SECONDS + CALM_TIMEOUT_SECONDS))
  echo "Attente du retour à une copie de chaque, $CALM_TIMEOUT_SECONDS secondes au plus..."
  until [ "$(last_ready_copies)" = "1 1" ] || [ "$SECONDS" -ge "$deadline" ]; do
    sleep "$COPIES_PERIOD_SECONDS"
  done
}

# summarize_copies <colonne de copies.txt>
# Donne les copies prêtes au premier relevé, au plus, puis au dernier.
summarize_copies() {
  awk -v column="$1" '
    NR == 1 { before = $column }
    $column > peak { peak = $column }
    { after = $column }
    END { print before, peak + 0, after }' "$copies_file"
}

# Parti d'une copie au plus (require_single_catalog_copy), Catalog doit passer à plusieurs,
# puis revenir à une seule.
catalog_scaled_up_and_down() {
  [ "$catalog_peak" -gt 1 ] && [ "$catalog_after" -eq 1 ]
}

is_short_load=false
case "$*" in
  "") ;;
  --short) is_short_load=true ;;
  *) refuse_start "« $* » n'est pas une option. Usage : bash tests/performance/run-lunch-peak.sh [--short]" ;;
esac

require_tools "$readme_file" minikube docker jq
require_docker_answering "$readme_file"
require_cluster_answering

deployments="$(cluster_kubectl get deployments --output=json)"
require_deployments "$CATALOG" order-service payment-service notification-service "$GATEWAY" keycloak
require_mock_provider notification-service NOTIFICATION_PROVIDER
require_mock_provider payment-service PAYMENT_PROVIDER
require_running_notification
if [ "$is_short_load" = false ]; then
  require_single_catalog_copy
fi
require_no_other_load
require_k6_image

public_url="$(read_deployment_variable "$GATEWAY" PUBLIC_URL)"
web_origin="$(read_deployment_variable "$GATEWAY" WEB_ORIGIN)"
node_port="$(cluster_kubectl get service "$GOODFOOD_GATEWAY_SERVICE" --output=jsonpath='{.spec.ports[0].nodePort}')"
node_address="$(minikube ip -p "$GOODFOOD_MINIKUBE_PROFILE"):$node_port"
demo_password="$(cluster_kubectl get secret keycloak-demo-users --output=json |
  jq -r '.data.password | @base64d' | tr -d '\r')"

mkdir -p "$results_dir"
rm -f "$results_dir/report.html" "$results_dir/summary.json" "$copies_file"
trap stop_own_processes EXIT
record_copies
keep_recording_copies &
copies_recorder_pid=$!

echo "Courbes en direct : http://localhost:$DASHBOARD_PORT. Fermer cette page à la fin : k6 l'attend pour finir."
k6_exit_code=0
if [ "$is_short_load" = true ]; then
  # Un point toutes les 2 secondes : au rythme par défaut, 10 secondes, un essai si court
  # donnerait un rapport sans courbe.
  play_load short 2s || k6_exit_code=$?
else
  play_load full 10s || k6_exit_code=$?
fi
save_k6_files
if [ "$is_short_load" = false ]; then
  wait_for_single_copies
fi

read -r catalog_before catalog_peak catalog_after <<<"$(summarize_copies 2)"
read -r gateway_before gateway_peak gateway_after <<<"$(summarize_copies 3)"
echo
printf '%-24s %8s %8s %8s\n' \
  "Copies prêtes" avant "au plus" après \
  "$CATALOG" "$catalog_before" "$catalog_peak" "$catalog_after" \
  "$GATEWAY" "$gateway_before" "$gateway_peak" "$gateway_after"
printf '\n%s\n' "Preuves dans $results_dir : report.html, summary.json et copies.txt."

if [ "$k6_exit_code" -eq "$DOCKER_RUN_FAILED" ]; then
  echo "Essai au rouge : Docker n'a pas pu lancer k6. Sa raison est plus haut." >&2
  exit "$k6_exit_code"
fi
if [ "$k6_exit_code" -ne 0 ]; then
  echo "Essai au rouge : k6 a fini avec le code $k6_exit_code." >&2
  exit "$k6_exit_code"
fi
if [ "$is_short_load" = false ] && ! catalog_scaled_up_and_down; then
  echo "Essai au rouge : aucune requête en échec, mais $CATALOG devait gagner au moins une copie, puis revenir à une seule." >&2
  exit "$EXIT_COPIES_NOT_SCALED"
fi
echo "Essai au vert."
