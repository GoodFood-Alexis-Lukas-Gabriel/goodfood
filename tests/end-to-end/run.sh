#!/usr/bin/env bash
# Passe deux vraies commandes dans le GoodFood installé, comme un client : l'une est payée,
# l'autre a son paiement refusé et s'annule. Quand un service ne comprend plus les messages
# d'un autre, chacun garde ses propres tests au vert : seul cet essai le voit.
#
#   bash tests/end-to-end/run.sh
#
# GoodFood doit être ouvert (« Ouvrir GoodFood », infra/minikube/README.md). Ce que l'essai ne
# teste pas encore, et ce qu'il laisse dans GoodFood : README.md, à côté.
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

# Une commande finit en quelques secondes. 60 s laissent à la Saga le temps de renvoyer un
# message (30 s), mais pas celui d'abandonner (décision D-28).
ORDER_TIMEOUT_SECONDS=60
LOG_TIMEOUT_SECONDS=30

# Les services dont le journal s'affiche au rouge. Aucun avant la première commande : ils
# n'auraient rien à dire.
logged_services=""

# Seulement ce que le service a écrit depuis le début de cet essai.
read_service_log() {
  cluster_kubectl logs "deployment/$GOODFOOD_RELEASE-$1" --since="$((SECONDS + 1))s"
}

# Une entrée de journal .NET tient sur plusieurs lignes : l'en-tête, puis le texte en retrait.
# Sont retirées : les entrées d'information de .NET, dont chaque requête SQL d'Order et chacun
# de ses appels à Catalog, et les entrées répétées, comme celle que la Saga écrit chaque
# seconde quand Delivery manque.
print_service_logs() {
  local service
  cluster_kubectl get pods
  for service in $logged_services; do
    printf '\n--- %s, pendant ce test\n' "$service"
    read_service_log "$service" | awk '
      function show() {
        if (entry !~ /^info: (Microsoft|System\.Net\.Http)\./ && !(entry in shown)) print entry
        shown[entry] = 1
      }
      /^[^ ]/ { if (NR > 1) show(); entry = $0; next }
      { entry = entry "\n" $0 }
      END { if (NR > 0) show() }' || echo "Journal illisible."
  done
}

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

# wait_for_log_line <service> <texte> <identifiant de la commande>
# `awk` au lieu de `grep -q` : `grep` n'attend pas la fin du journal, et pipefail y verrait un
# échec.
wait_for_log_line() {
  local service="$1" text="$2" order_id="$3" deadline=$((SECONDS + LOG_TIMEOUT_SECONDS))
  until read_service_log "$service" | awk -v text="$text" -v id="$order_id" \
    'index($0, text) && index($0, id) { found = 1 } END { exit !found }'; do
    if [ "$SECONDS" -ge "$deadline" ]; then return 1; fi
    sleep 1
  done
}

if [ $# -gt 0 ]; then
  refuse_start "« $* » : ce script ne prend aucune option."
fi

require_tools infra/minikube/README.md minikube jq curl openssl
require_cluster_answering

deployments="$(cluster_kubectl get deployments --output=json)" ||
  refuse_start "Les services installés dans le cluster $GOODFOOD_MINIKUBE_PROFILE ne se lisent pas. La raison est juste au-dessus."
require_deployments catalog-service order-service saga-orchestrator payment-service spring-cloud-gateway keycloak
require_ready_pods saga-orchestrator payment-service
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
echo "ok     connexion de $CLIENT_ACCOUNT"

choose_menu_item ||
  fail_test "carte : aucun plat disponible à plus de $PRICE_FLOOR_EUROS € et à $PAYMENT_MOCK_LIMIT_EUROS € au plus. Dernière réponse : $answer_status $answer_body"
echo "ok     carte de $restaurant_name : $menu_item_name à $menu_item_price €"

logged_services="order-service saga-orchestrator payment-service"
if [ "$notification_is_installed" = true ]; then
  logged_services="$logged_services notification-service"
fi
trial_id="end-to-end-$(openssl rand -hex 8 | tr -d '\r')"

# Avec Delivery, la commande quitte PAID tout de suite : les statuts qui suivent comptent aussi.
create_order "$trial_id-paid" 1
paid_order_id="$order_id"
expect_order_status "commande payée" PAID DELIVERY_PENDING IN_DELIVERY DELIVERED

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
  wait_for_log_line notification-service "E-mail simulé" "$paid_order_id" ||
    fail_test "e-mail simulé : rien pour la commande $paid_order_id dans le journal de Notification après $LOG_TIMEOUT_SECONDS s"
  echo "ok     e-mail simulé pour la commande $paid_order_id"
else
  echo "Notification n'est pas installée : e-mail pas testé."
fi

echo
if [ -z "$(read_deployment delivery-service .metadata.name)" ]; then
  echo "PAS TESTÉ : la livraison et la clôture de la Saga (Delivery n'est pas installé)."
else
  echo "PAS TESTÉ : la livraison et la clôture de la Saga. Delivery est installé : la suite de ce test est à écrire (GF-76)."
fi
echo "Essai au vert, jusqu'au paiement seulement."
