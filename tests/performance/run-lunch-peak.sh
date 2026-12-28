#!/usr/bin/env bash
# Joue le pic de midi sur le GoodFood installé dans Minikube, et montre que rien n'échoue,
# que les réponses restent rapides, que chaque commande est payée une seule fois, et que des
# copies de Catalog s'ajoutent, puis repartent.
# La charge est dans lunch-peak.js : k6 la joue dans un conteneur, à côté du cluster.
#
#   bash tests/performance/run-lunch-peak.sh [--short]
#
# --short joue la petite charge de la CD : rien ne doit échouer, et chaque commande doit être
# payée une seule fois, mais ni les copies ni le temps de réponse ne comptent.
#
# Range dans tests/performance/results/, qui n'entre pas dans Git, à la place des fichiers
# de l'essai précédent :
#   report.html   les courbes de k6
#   summary.json  ses mesures
#   copies.txt    les copies prêtes de Catalog et de la gateway, relevées pendant l'essai
#   payments.txt  une ligne par commande : son identifiant, son statut chez Order, ses
#                 paiements acceptés, leur fournisseur, et le verdict
#
# Codes de sortie : 0 si tout va bien ; EXIT_PRECHECK_REFUSED (infra/startup-checks.sh)
# quand un contrôle de départ refuse ; EXIT_COPIES_NOT_SCALED, EXIT_PAYMENTS_NOT_CONFIRMED et
# DOCKER_RUN_FAILED, plus bas ; sinon, celui de k6, 99 quand une requête ou un contrôle a
# échoué, ou quand les réponses sont trop lentes.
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

# Au bout de 105 s, la Saga abandonne et annule la commande : 3 envois, 30 s d'attente pour
# chacun, et 5 s au plus avant qu'elle voie le délai dépassé (SagaTimeouts.cs). Les 15 s de
# plus laissent aux messages le temps d'arriver.
PAYMENT_TIMEOUT_SECONDS=120
PAYMENTS_PERIOD_SECONDS=3
DATABASE_READ_ATTEMPTS=3
DATABASE_READ_PAUSE_SECONDS=5
FAULTY_ORDERS_SHOWN=10

EXIT_COPIES_NOT_SCALED=4      # aucune requête en échec, mais Catalog n'a pas gagné puis rendu de copie
EXIT_PAYMENTS_NOT_CONFIRMED=5 # une commande payée plusieurs fois, ou pas du tout, ou le contrôle n'a pas pu se faire
DOCKER_RUN_FAILED=125         # code de `docker run` quand le conteneur n'a pas démarré

readme_file=infra/minikube/README.md
load_script=tests/performance/lunch-peak.js
results_dir=tests/performance/results
copies_file="$results_dir/copies.txt"
payments_file="$results_dir/payments.txt"

copies_recorder_pid=""

# read_deployment <chart> <expression jq>
# Lit la réponse gardée dans deployments : une seule lecture du cluster sert à tous les
# contrôles des Deployments. Le `tr` : sous Git Bash, un jq.exe natif finit ses lignes par CRLF.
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

# require_ready_pods <chart>...
# Arrêtée, Notification laisserait ses messages dans RabbitMQ, et enverrait tout à son
# retour, peut-être avec Mailjet. Sans Payment ou la Saga, aucune commande ne serait payée.
require_ready_pods() {
  local chart
  for chart in "$@"; do
    if [ "$(read_deployment "$chart" '.status.readyReplicas // 0')" -eq 0 ]; then
      refuse_start "$chart n'a aucun pod prêt : ses messages attendraient dans RabbitMQ, et partiraient à son retour."
    fi
  done
}

# require_mock_provider <chart> <variable d'environnement>
# Lit chaque pod, pas le Deployment : après un retour au simulateur raté, l'ancien pod tourne
# encore avec le vrai fournisseur. Seul le mot exact est accepté, dans tous les pods : une
# autre écriture pourrait choisir un vrai fournisseur.
require_mock_provider() {
  local chart="$1" variable="$2" pods providers
  pods="$(cluster_kubectl get pods --selector="app.kubernetes.io/name=$chart" --output=json)"
  providers="$(jq -r --arg variable "$variable" '
    [.items[] | select(.status.phase != "Succeeded" and .status.phase != "Failed")
      | .spec.containers[].env[]? | select(.name == $variable) | .value]
    | unique | join(", ")' <<<"$pods" | tr -d '\r')"
  if [ "$providers" != mock ]; then
    refuse_start "$chart tourne avec $variable=$providers. La charge n'accepte que « mock » : elle passe des centaines de commandes, qui appelleraient un vrai fournisseur.
Revenir au simulateur : bash infra/minikube/deploy-goodfood.sh, sans option"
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

# read_summary <expression jq>
# Ne rend rien quand k6 n'a pas écrit summary.json.
read_summary() {
  jq -r "$1" "$results_dir/summary.json" 2>/dev/null | tr -d '\r' || true
}

# read_database <base> <requête SQL>
# Depuis son propre pod, PostgreSQL ne demande pas de mot de passe (infra/data/README.md).
read_database() {
  # shellcheck disable=SC2016 # variables du pod, pas de ce script
  cluster_kubectl exec "statefulset/$1" -- sh -c \
    'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" --no-psqlrc --tuples-only --no-align --field-separator=" " -c "$1"' \
    sh "$2" || { echo "La base $1 ne se lit pas." >&2; return 1; }
}

# Une lecture manquée ne vaut pas zéro. Son erreur ne s'affiche pas ici : save_payments relit
# la même base, et la montre si elle dure.
# « En attente », pas « fini » : quand Payment ne répond pas, la Saga annule les commandes,
# et l'attente s'arrête sans un seul paiement.
wait_for_payments() {
  local wait_started_at="$SECONDS" waited_seconds pending_orders
  echo "Attente de la fin des paiements, $PAYMENT_TIMEOUT_SECONDS secondes au plus..."
  while true; do
    pending_orders="$(read_database order-db "
      SELECT count(*) FROM orders
      WHERE status = 'PENDING_PAYMENT' AND created_at >= '$load_started_at'" 2>/dev/null)" ||
      pending_orders="?"
    waited_seconds=$((SECONDS - wait_started_at))
    if [ "$pending_orders" = 0 ]; then
      echo "Plus aucune commande en attente de paiement, après $waited_seconds s."
      return
    fi
    if [ "$waited_seconds" -ge "$PAYMENT_TIMEOUT_SECONDS" ]; then
      echo "Commandes encore en attente de paiement après $waited_seconds s : $pending_orders."
      return
    fi
    sleep "$PAYMENTS_PERIOD_SECONDS"
  done
}

# Rend 1, sans écrire payments.txt, quand une base ne se lit pas : aucune commande n'est
# alors dite « pas payée ».
# Order d'abord, Payment ensuite : un paiement est écrit avant que sa commande passe à PAID,
# la seconde lecture le trouve donc toujours. Celui de la mise en route, dont la commande
# n'est pas dans la liste, est ignoré.
save_payments() {
  local attempt=1 orders payments
  until orders="$(read_database order-db "
      SELECT 'order', id, status
      FROM orders
      WHERE created_at >= '$load_started_at'
      ORDER BY created_at")" &&
    payments="$(read_database payment-db "
      SELECT 'payment', order_id, count(*) FILTER (WHERE status = 'AUTHORIZED'), string_agg(DISTINCT provider, '+')
      FROM payments
      WHERE created_at >= '$load_started_at'
      GROUP BY order_id")"; do
    if [ "$attempt" -ge "$DATABASE_READ_ATTEMPTS" ]; then
      return 1
    fi
    attempt=$((attempt + 1))
    sleep "$DATABASE_READ_PAUSE_SECONDS"
  done
  printf '%s\n' "$payments" "$orders" | awk '
    $1 == "payment" { accepted[$2] = $3; provider[$2] = $4 }
    $1 == "order" {
      count = accepted[$2] + 0
      if (count == 0) verdict = "pas-payée"
      else if (count > 1) verdict = "payée-plusieurs-fois"
      else if (provider[$2] != "mock") verdict = "hors-du-mock"
      else if ($3 == "PENDING_PAYMENT" || $3 == "CANCELLED") verdict = "payée-sans-suite"
      else verdict = "payée-une-fois"
      print $2, $3, count, (provider[$2] == "" ? "-" : provider[$2]), verdict
    }' >"$payments_file"
}

faulty_orders() {
  awk '$5 != "payée-une-fois"' "$payments_file"
}

# `awk` au lieu de `head` : `head` n'attend pas la fin de la liste, et pipefail arrêterait
# le script.
print_payments() {
  echo "Commandes créées pendant l'essai : $stored_orders, pour $created_orders comptées par k6."
  awk '
    { orders[$5]++ }
    END {
      count = split("payée-une-fois pas-payée payée-plusieurs-fois payée-sans-suite hors-du-mock", verdicts)
      for (i = 1; i <= count; i++) printf "%7d  %s\n", orders[verdicts[i]], verdicts[i]
    }' "$payments_file"
  faulty_orders | awk -v shown="$FAULTY_ORDERS_SHOWN" 'NR <= shown'
}

# Moins de commandes en base que k6 n'en a compté : il en manque. Plus n'est pas un défaut :
# k6 ne compte pas une commande dont la réponse s'est perdue.
every_order_paid_once() {
  [ "$stored_orders" -gt 0 ] && [ "$stored_orders" -ge "$created_orders" ] && [ -z "$(faulty_orders)" ]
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
require_deployments "$CATALOG" order-service payment-service saga-orchestrator notification-service "$GATEWAY" keycloak
require_ready_pods notification-service payment-service saga-orchestrator
require_mock_provider notification-service NOTIFICATION_PROVIDER
require_mock_provider payment-service PAYMENT_PROVIDER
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
rm -f "$results_dir/report.html" "$results_dir/summary.json" "$copies_file" "$payments_file"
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

# Vide quand la charge n'est pas partie : il n'y a alors aucun paiement à contrôler.
load_started_at="$(read_summary '.loadStartedAt // empty')"
if [ -n "$load_started_at" ]; then
  wait_for_payments
fi
if [ "$is_short_load" = false ]; then
  wait_for_single_copies
fi
# Après l'attente des copies : un second paiement en retard a plus de temps pour se montrer.
payments_checked=false
if [ -n "$load_started_at" ] && save_payments; then
  payments_checked=true
fi

read -r catalog_before catalog_peak catalog_after <<<"$(summarize_copies 2)"
read -r gateway_before gateway_peak gateway_after <<<"$(summarize_copies 3)"
echo
printf '%-24s %8s %8s %8s\n' \
  "Copies prêtes" avant "au plus" après \
  "$CATALOG" "$catalog_before" "$catalog_peak" "$catalog_after" \
  "$GATEWAY" "$gateway_before" "$gateway_peak" "$gateway_after"
evidence_files="report.html, summary.json et copies.txt"
if [ "$payments_checked" = true ]; then
  evidence_files="report.html, summary.json, copies.txt et payments.txt"
  stored_orders="$(wc -l <"$payments_file")"
  created_orders="$(read_summary '.metrics.created_orders.count // 0')"
  echo
  print_payments
fi
printf '\n%s\n' "Preuves dans $results_dir : $evidence_files."

if [ "$k6_exit_code" -eq "$DOCKER_RUN_FAILED" ]; then
  echo "Essai au rouge : Docker n'a pas pu lancer k6. Sa raison est plus haut." >&2
  exit "$k6_exit_code"
fi
if [ "$k6_exit_code" -ne 0 ]; then
  echo "Essai au rouge : k6 a fini avec le code $k6_exit_code." >&2
  exit "$k6_exit_code"
fi
if [ "$payments_checked" = false ]; then
  if [ -z "$load_started_at" ]; then
    echo "summary.json ne donne pas l'heure de départ de la charge." >&2
  fi
  echo "Essai au rouge : les paiements n'ont pas été contrôlés. La raison est plus haut." >&2
  exit "$EXIT_PAYMENTS_NOT_CONFIRMED"
fi
if ! every_order_paid_once; then
  echo "Essai au rouge : chaque commande devait être payée une seule fois." >&2
  exit "$EXIT_PAYMENTS_NOT_CONFIRMED"
fi
if [ "$is_short_load" = false ] && ! catalog_scaled_up_and_down; then
  echo "Essai au rouge : aucune requête en échec, mais $CATALOG devait gagner au moins une copie, puis revenir à une seule." >&2
  exit "$EXIT_COPIES_NOT_SCALED"
fi
echo "Essai au vert."
