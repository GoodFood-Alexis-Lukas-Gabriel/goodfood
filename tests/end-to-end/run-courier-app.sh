#!/usr/bin/env bash
# Livre deux commandes avec l'appli du livreur, sur un téléphone Android simulé : la seconde sans
# réseau, avec l'appli arrêtée au milieu. run.sh, à côté, joue le livreur par l'API : il ne voit ni
# une connexion qui ne revient plus dans l'appli, ni un GPS qui ne répond plus.
#
#   bash tests/end-to-end/run-courier-app.sh
#
# GoodFood doit être ouvert (« Ouvrir GoodFood », infra/minikube/README.md), et l'appli installée
# sur un téléphone simulé allumé (apps/courier-mobile/README.md). Le parcours est écrit dans
# apps/courier-mobile/tests/. Quand GitHub le joue : README.md, à côté.
#
# Codes de sortie : 0 si tout ce qui est testé passe ; EXIT_PRECHECK_REFUSED (infra/startup-checks.sh)
# quand un contrôle de départ refuse, avant toute commande ; 1 quand une étape échoue, connexion comprise.
set -euo pipefail

cd "$(dirname "$0")/../.."
# shellcheck source=../../infra/minikube/cluster-settings.sh
source infra/minikube/cluster-settings.sh
# shellcheck source=../../infra/startup-checks.sh
source infra/startup-checks.sh
# shellcheck source=../demo-orders.sh
source tests/demo-orders.sh

app=fr.goodfood.courier
app_readme=apps/courier-mobile/README.md
# Le même délai que dans run.sh, pour la même raison.
ORDER_TIMEOUT_SECONDS=60

fail_test() {
  printf 'ÉCHEC  %s\n\nEssai au rouge.\n' "$1" >&2
  exit 1
}

# Le parcours change la position du téléphone, efface les données de l'appli et coupe son réseau :
# jamais sur un vrai téléphone, ni sur le mauvais.
require_simulated_phone() {
  local phones
  phones="$(adb devices | tr -d '\r' | awk '$2 == "device" { print $1 }')"
  case "$phones" in
    *"$line_break"*) refuse_start "Plusieurs téléphones sont branchés. N'en garder qu'un, simulé." ;;
    emulator-*) ;;
    *) refuse_start "Aucun téléphone simulé n'est allumé. Le créer et le démarrer : « Préparer la démonstration » dans $app_readme." ;;
  esac
  if [ -z "$(adb shell pm path "$app")" ]; then
    refuse_start "L'appli du livreur n'est pas installée sur le téléphone simulé. L'installer : voir $app_readme."
  fi
}

# order_delivery_to <rue>
# Commande un plat à livrer à cette adresse, et attend que la course soit proposée aux livreurs.
# Remplit order_id.
order_delivery_to() {
  local deadline
  delivery_street="$1"
  send_order "courier-app-$(openssl rand -hex 8 | tr -d '\r')" 1
  order_id="$(read_answer .id)"
  if [ "$answer_status" != 201 ] || [ -z "$order_id" ]; then
    fail_test "commande à livrer au $delivery_street : 201 et un identifiant attendus, réponse $answer_status. $answer_body"
  fi
  deadline=$((SECONDS + ORDER_TIMEOUT_SECONDS))
  while true; do
    call_gateway_as "$courier_token" GET /delivery/deliveries/available
    if [ -n "$(read_answer ".[] | select(.orderId == \"$order_id\") | .id")" ]; then break; fi
    if [ "$SECONDS" -ge "$deadline" ]; then
      fail_test "course au $delivery_street : pas proposée aux livreurs après $ORDER_TIMEOUT_SECONDS s. Dernière réponse : $answer_status. Delivery ne montre que les 50 plus anciennes : un test de charge en laisse davantage."
    fi
    sleep 1
  done
  echo "ok     commande payée, et course proposée aux livreurs : $delivery_street"
}

# expect_delivered <identifiant de la commande> <rue>
expect_delivered() {
  wait_for_order_status "$1" "$ORDER_TIMEOUT_SECONDS" DELIVERED ||
    fail_test "commande du $2 : DELIVERED attendu, $order_status après $ORDER_TIMEOUT_SECONDS s au plus"
  echo "ok     commande livrée pour le client aussi : $2"
}

if [ $# -gt 0 ]; then
  refuse_start "« $* » : ce script ne prend aucune option."
fi

require_tools infra/minikube/README.md minikube jq curl openssl
require_tools "$app_readme" adb python3
require_simulated_phone
require_cluster_answering
require_goodfood_ready

client_token="$(bash infra/keycloak/print-demo-token.sh demo-client)" || fail_test "connexion de demo-client"
courier_token="$(bash infra/keycloak/print-demo-token.sh demo-livreur)" || fail_test "connexion de demo-livreur"
# Lu par le parcours dans son environnement : en argument, la liste des programmes du PC le montrerait.
DEMO_PASSWORD="$(read_demo_password)"
hide_in_github_log "$client_token" "$courier_token" "$DEMO_PASSWORD"

choose_menu_item ||
  fail_test "carte : aucun plat disponible à plus de $PRICE_FLOOR_EUROS € et à $PAYMENT_MOCK_LIMIT_EUROS € au plus. Dernière réponse : $answer_status $answer_body"

# Des adresses que le livreur ne confond pas avec celles d'un autre essai, resté dans sa liste.
trial_id="$(openssl rand -hex 2 | tr -d '\r')"
STREET="8 rue des Stations, essai $trial_id"
STREET_WITHOUT_NETWORK="14 rue Esquermoise, essai $trial_id"
order_delivery_to "$STREET"
first_order_id="$order_id"
order_delivery_to "$STREET_WITHOUT_NETWORK"
second_order_id="$order_id"

export DEMO_PASSWORD STREET STREET_WITHOUT_NETWORK
python3 apps/courier-mobile/tests/courier_journey.py ||
  fail_test "parcours du livreur dans l'appli : la raison est juste au-dessus, l'écran dans apps/courier-mobile/test-results/phone/"

# Un jeton vaut 5 minutes : le parcours peut durer plus longtemps sur la machine de GitHub.
client_token="$(bash infra/keycloak/print-demo-token.sh demo-client)" || fail_test "nouvelle connexion de demo-client"
hide_in_github_log "$client_token"
expect_delivered "$first_order_id" "$STREET"
expect_delivered "$second_order_id" "$STREET_WITHOUT_NETWORK"

echo
echo "Essai au vert."
