#!/usr/bin/env bash
# Passe deux vraies commandes dans le GoodFood installé, comme un client : l'une est payée, puis
# livrée par le livreur de démonstration, l'autre a son paiement refusé et s'annule. Quand un
# service ne comprend plus les messages d'un autre, chacun garde ses propres tests au vert :
# seul cet essai le voit.
#
#   bash tests/end-to-end/run.sh
#
# GoodFood doit être ouvert (« Ouvrir GoodFood », infra/minikube/README.md). Ce que l'essai ne
# teste pas, et ce qu'il laisse dans GoodFood : README.md, à côté.
#
# Codes de sortie : 0 si tout ce qui est testé passe ; EXIT_PRECHECK_REFUSED
# (infra/startup-checks.sh) quand un contrôle de départ refuse, avant toute commande ; 1 quand
# une étape échoue, connexion comprise.
set -euo pipefail

cd "$(dirname "$0")/../.."
# shellcheck source=../../infra/minikube/cluster-settings.sh
source infra/minikube/cluster-settings.sh
# shellcheck source=../../infra/startup-checks.sh
source infra/startup-checks.sh
# shellcheck source=../demo-orders.sh
source tests/demo-orders.sh

CLIENT_ACCOUNT=demo-client
COURIER_ACCOUNT=demo-livreur

# Chaque étape d'une commande prend quelques secondes. 60 s laissent à la Saga le temps de
# renvoyer un message (30 s), mais pas celui d'abandonner (décision D-28).
ORDER_TIMEOUT_SECONDS=60
LOG_TIMEOUT_SECONDS=30
# Le livreur bouge pendant que le client écoute, une fois passées les 8 s laissées au suivi
# pour s'ouvrir. Il reste ensuite 7 s à Delivery, qui relit sa base toutes les 2 s, pour
# montrer la nouvelle position.
STREAM_OPENING_SECONDS=8
STREAM_LISTENING_SECONDS=15

# Les services dont le journal s'affiche au rouge. Aucun avant la première commande : ils
# n'auraient rien à dire.
logged_services=""
log_start=0

# Le livreur envoie sa seconde position en arrière-plan : arrêter l'essai l'arrête aussi.
courier_pid=""
stop_courier() {
  if [ -n "$courier_pid" ]; then kill "$courier_pid" 2>/dev/null || true; fi
}
trap stop_courier EXIT

# Ne pas l'appeler dans un `$(…)` : exit n'y quitterait que le sous-shell.
fail_test() {
  printf 'ÉCHEC  %s\n\n' "$1" >&2
  # `|| true` : un diagnostic incomplet ne remplace pas le résultat du test.
  print_service_logs >&2 || true
  printf '\n%s\n' "Essai au rouge." >&2
  exit 1
}

# create_order <clé> <quantité>
# Remplit order_id.
create_order() {
  local key="$1" quantity="$2"
  send_order "$key" "$quantity"
  order_id="$(read_answer .id)"
  if [ "$answer_status" != 201 ] || [ -z "$order_id" ]; then
    fail_test "commande de $quantity × $menu_item_name : 201 et un identifiant attendus, réponse $answer_status. $answer_body"
  fi
  echo "ok     commande de $(read_answer .totalAmount) € créée : $order_id"
}

# wait_for_order_status <identifiant> <secondes> <statut accepté>...
# Remplit order_status, le dernier statut lu. Rend 1 au bout du délai, ou tout de suite si la
# commande est finie autrement.
wait_for_order_status() {
  local order_id="$1" deadline=$((SECONDS + $2)) read_status accepted
  shift 2
  order_status=illisible
  while true; do
    call_gateway GET "/orders/$order_id"
    read_status="$(read_answer .status)"
    if [ "$answer_status" = 200 ] && [ -n "$read_status" ]; then
      order_status="$read_status"
      for accepted in "$@"; do
        if [ "$order_status" = "$accepted" ]; then return 0; fi
      done
      case "$order_status" in CANCELLED | DELIVERED) return 1 ;; esac
    fi
    if [ "$SECONDS" -ge "$deadline" ]; then return 1; fi
    sleep 1
  done
}

# expect_order_status <nom de l'étape> <statut accepté>...
# Attend la commande que create_order vient de passer.
expect_order_status() {
  local step="$1" started_at="$SECONDS" waited_seconds last_answer=""
  shift
  if wait_for_order_status "$order_id" "$ORDER_TIMEOUT_SECONDS" "$@"; then
    echo "ok     $step : $order_status en $((SECONDS - started_at)) s"
    return
  fi
  waited_seconds=$((SECONDS - started_at))
  if [ "$waited_seconds" -lt "$ORDER_TIMEOUT_SECONDS" ]; then
    fail_test "$step : $order_status après $waited_seconds s"
  fi
  if [ "$answer_status" != 200 ]; then
    last_answer=" (dernière réponse : $answer_status)"
  fi
  fail_test "$step : toujours $order_status après $waited_seconds s$last_answer"
}

# wait_for_mission <identifiant de la commande>
# Remplit mission_id : la Saga demande la livraison à Delivery une fois la commande payée. Le
# client la trouve par sa commande. La liste du livreur ne montre que les 50 plus anciennes, et
# le test de charge en laisse davantage.
wait_for_mission() {
  local order_id="$1" deadline=$((SECONDS + ORDER_TIMEOUT_SECONDS))
  while true; do
    call_gateway GET "/delivery/deliveries/by-order/$order_id"
    mission_id="$(read_answer .deliveryId)"
    if [ "$answer_status" = 200 ] && [ -n "$mission_id" ]; then return 0; fi
    if [ "$SECONDS" -ge "$deadline" ]; then return 1; fi
    sleep 1
  done
}

# advance_mission <nom de l'étape> <action du livreur> <statut attendu>
advance_mission() {
  local step="$1" action="$2" expected_status="$3"
  call_gateway_as "$courier_token" POST "/delivery/deliveries/$mission_id/$action"
  if [ "$answer_status" != 200 ] || [ "$(read_answer .status)" != "$expected_status" ]; then
    fail_test "$step : 200 et $expected_status attendus, réponse $answer_status. $answer_body"
  fi
  echo "ok     $step : $expected_status"
}

# send_position <point> <ancienneté du relevé, en secondes>
send_position() {
  local point="$1" age_seconds="$2" position
  position="$(jq -c --argjson age "$age_seconds" '. + {recordedAt: (now - $age | floor | todate)}' <<<"$point" |
    tr -d '\r')"
  call_gateway_as "$courier_token" POST "/delivery/deliveries/$mission_id/positions" \
    --header "Content-Type: application/json" --data "$position"
  if [ "$answer_status" != 204 ]; then
    fail_test "position du livreur : 204 attendu, réponse $answer_status. $answer_body"
  fi
}

# listen_to_tracking <identifiant de la commande>
# Écoute le flux de suivi, comme le site. Remplit seen_positions : les positions reçues, dans
# l'ordre, une par ligne.
# --no-show-error : couper l'écoute est voulu, curl n'a pas à le signaler.
listen_to_tracking() {
  call_gateway GET "/delivery/deliveries/by-order/$1/stream" \
    --no-show-error --max-time "$STREAM_LISTENING_SECONDS"
  # Un message coupé par la fin de l'écoute n'est pas du JSON : jq s'arrête dessus.
  seen_positions="$(awk '/^data: / { print substr($0, 7) }' <<<"$answer_body" |
    jq -c '.lastPosition | {longitude, latitude}' 2>/dev/null | tr -d '\r' | uniq)" || true
}

# deliver_order <identifiant de la commande>
# Joue le livreur, de la mission proposée à la remise du repas, pendant que le client suit.
deliver_order() {
  local order_id="$1" started_at="$SECONDS" route_start route_destination
  wait_for_mission "$order_id" ||
    fail_test "mission de livraison : aucune pour la commande après $ORDER_TIMEOUT_SECONDS s. Dernière réponse : $answer_status $answer_body"
  echo "ok     mission de livraison créée en $((SECONDS - started_at)) s : $mission_id"

  advance_mission "mission acceptée par $COURIER_ACCOUNT" accept ACCEPTED
  advance_mission "repas récupéré au restaurant" pickup PICKED_UP
  expect_order_status "commande en livraison" IN_DELIVERY

  call_gateway_as "$courier_token" GET "/delivery/deliveries/$mission_id/route"
  if [ "$answer_status" != 200 ]; then
    fail_test "trajet du livreur : 200 attendu, réponse $answer_status. $answer_body"
  fi
  route_start="$(read_answer '.start | {longitude, latitude} | tojson')"
  route_destination="$(read_answer '.destination | {longitude, latitude} | tojson')"
  send_position "$route_start" 10
  (
    sleep "$STREAM_OPENING_SECONDS"
    send_position "$route_destination" 0
  ) &
  courier_pid=$!
  listen_to_tracking "$order_id"
  wait "$courier_pid" || exit 1 # send_position a déjà dit pourquoi
  courier_pid=""
  if [ "$seen_positions" != "$route_start$line_break$route_destination" ]; then
    fail_test "suivi en direct : $route_start puis $route_destination attendus, réponse $answer_status, positions reçues : ${seen_positions:-aucune}"
  fi
  echo "ok     livreur suivi en direct par $CLIENT_ACCOUNT, du restaurant à l'adresse de livraison"

  advance_mission "repas remis au client" complete DELIVERED
  # Order ne prend ce statut que sur l'ordre de la Saga, quand elle a fini.
  expect_order_status "commande livrée, Saga close" DELIVERED
}

# wait_for_log_line <service> <texte> <autre texte>
# Attend une ligne qui porte les deux.
# `awk` au lieu de `grep -q` : `grep` n'attend pas la fin du journal, et pipefail y verrait un
# échec.
wait_for_log_line() {
  local service="$1" text="$2" other_text="$3" deadline=$((SECONDS + LOG_TIMEOUT_SECONDS))
  until read_service_log "$service" | awk -v text="$text" -v other_text="$other_text" \
    'index($0, text) && index($0, other_text) { found = 1 } END { exit !found }'; do
    if [ "$SECONDS" -ge "$deadline" ]; then return 1; fi
    sleep 1
  done
}

# expect_simulated_email <objet de l'e-mail> <identifiant de la commande>
# Le simulateur écrit dans son journal l'objet de chaque e-mail qu'il n'envoie pas.
expect_simulated_email() {
  local subject="$1" order_id="$2"
  wait_for_log_line notification-service "$subject" "$order_id" ||
    fail_test "e-mail simulé « $subject » : rien pour la commande $order_id dans le journal de Notification après $LOG_TIMEOUT_SECONDS s"
  echo "ok     e-mail simulé « $subject »"
}

# expect_same_correlation <identifiant commun> <identifiant de la commande>
# Pour suivre une commande d'un service à l'autre, chacun écrit le même identifiant. Catalog ne
# l'écrit pas encore.
expect_same_correlation() {
  local correlation_id="$1" order_id="$2" service
  # À la création, la gateway ne connaît pas encore le numéro de la commande.
  if ! wait_for_log_line spring-cloud-gateway "$correlation_id" "POST /orders 201"; then
    logged_services="spring-cloud-gateway $logged_services"
    fail_test "suivi dans les journaux : la gateway n'a pas écrit $correlation_id"
  fi
  for service in $logged_services; do
    wait_for_log_line "$service" "$correlation_id" "$order_id" ||
      fail_test "suivi dans les journaux : $service n'a pas écrit $correlation_id avec la commande $order_id"
  done
  echo "ok     même identifiant de suivi dans les journaux : spring-cloud-gateway $logged_services"
}

if [ $# -gt 0 ]; then
  refuse_start "« $* » : ce script ne prend aucune option."
fi

require_tools infra/minikube/README.md minikube jq curl openssl
require_cluster_answering

deployments="$(cluster_kubectl get deployments --output=json)" ||
  refuse_start "Les services installés dans le cluster $GOODFOOD_MINIKUBE_PROFILE ne se lisent pas. La raison est juste au-dessus."
require_deployments catalog-service order-service saga-orchestrator payment-service delivery-service \
  spring-cloud-gateway keycloak
require_ready_pods saga-orchestrator payment-service delivery-service
require_mock_provider payment-service PAYMENT_PROVIDER \
  "Ce test n'accepte que « mock » : il choisit ses montants pour que ce simulateur accepte, puis refuse."
notification_is_installed=false
if [ -n "$(read_deployment notification-service .metadata.name)" ]; then
  notification_is_installed=true
  require_ready_pods notification-service
  require_mock_provider notification-service NOTIFICATION_PROVIDER \
    "Ce test n'accepte que « mock » : il n'envoie aucun vrai e-mail."
fi
public_url="$(read_deployment_variable spring-cloud-gateway PUBLIC_URL)"
require_open_gateway

client_token="$(bash infra/keycloak/print-demo-token.sh "$CLIENT_ACCOUNT")" ||
  fail_test "connexion de $CLIENT_ACCOUNT"
courier_token="$(bash infra/keycloak/print-demo-token.sh "$COURIER_ACCOUNT")" ||
  fail_test "connexion de $COURIER_ACCOUNT"
echo "ok     connexion de $CLIENT_ACCOUNT et de $COURIER_ACCOUNT"

choose_menu_item ||
  fail_test "carte : aucun plat disponible à plus de $PRICE_FLOOR_EUROS € et à $PAYMENT_MOCK_LIMIT_EUROS € au plus. Dernière réponse : $answer_status $answer_body"
echo "ok     carte de $restaurant_name : $menu_item_name à $menu_item_price €"

logged_services="order-service saga-orchestrator payment-service delivery-service"
if [ "$notification_is_installed" = true ]; then
  logged_services="$logged_services notification-service"
fi
trial_id="end-to-end-$(openssl rand -hex 8 | tr -d '\r')"

delivered_key="$trial_id-delivered"
create_order "$delivered_key" 1
delivered_order_id="$order_id"
# La mission se crée tout de suite après le paiement : le statut suivant prouve aussi le paiement.
expect_order_status "commande payée" PAID DELIVERY_PENDING
deliver_order "$delivered_order_id"

refused_quantity="$(jq -n --argjson price "$menu_item_price" --argjson limit "$PAYMENT_MOCK_LIMIT_EUROS" \
  '$limit / $price | floor + 1' | tr -d '\r')"
create_order "$trial_id-refused" "$refused_quantity"
refused_order_id="$order_id"
expect_order_status "commande annulée" CANCELLED

# Un paiement resté sans réponse annule aussi la commande : seul le journal de Payment dit
# « refusé ».
wait_for_log_line payment-service ": DECLINED (" "$refused_order_id" ||
  fail_test "paiement refusé par le simulateur : pas de DECLINED dans le journal de Payment après $LOG_TIMEOUT_SECONDS s"
echo "ok     paiement refusé par le simulateur, pas en panne : DECLINED"

if [ "$notification_is_installed" = true ]; then
  expect_simulated_email "Votre commande GoodFood est reçue" "$delivered_order_id"
  expect_simulated_email "Votre commande GoodFood est livrée" "$delivered_order_id"
else
  echo "Notification n'est pas installée : e-mails pas testés."
fi
expect_same_correlation "$delivered_key" "$delivered_order_id"

echo
echo "Essai au vert."
