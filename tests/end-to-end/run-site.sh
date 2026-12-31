#!/usr/bin/env bash
# Commande dans le GoodFood installé par les écrans du site, dans un vrai navigateur : une commande suivie
# jusqu'à la livraison, une autre dont le paiement est refusé. run.sh, à côté, passe par l'API : il ne voit
# ni une page cassée, ni un site que la gateway ne sert plus.
#
#   bash tests/end-to-end/run-site.sh [options de playwright test]
#   bash tests/end-to-end/run-site.sh --project=chrome      sans le moteur de Safari
#
# GoodFood doit être ouvert (« Ouvrir GoodFood », infra/minikube/README.md). Le parcours est écrit dans
# apps/customer-web/tests/ ; ce qu'il faut installer avant est dans README.md, à côté.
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

site_folder=apps/customer-web

fail_login() {
  printf 'ÉCHEC  connexion de %s\n' "$1" >&2
  exit 1
}

require_tools infra/minikube/README.md minikube jq curl openssl
require_tools tests/end-to-end/README.md npm
if [ ! -d "$site_folder/node_modules/@playwright" ]; then
  refuse_start "Playwright n'est pas installé. L'installer : voir « Le parcours par les écrans » dans tests/end-to-end/README.md."
fi
require_cluster_answering

require_goodfood_ready
require_deployments customer-web
require_ready_pods customer-web

# Lus par le parcours dans son environnement : en argument, la liste des programmes du PC les montrerait.
DEMO_PASSWORD="$(read_demo_password)"
CLIENT_TOKEN="$(bash infra/keycloak/print-demo-token.sh demo-client)" || fail_login demo-client
COURIER_TOKEN="$(bash infra/keycloak/print-demo-token.sh demo-livreur)" || fail_login demo-livreur
hide_in_github_log "$DEMO_PASSWORD" "$CLIENT_TOKEN" "$COURIER_TOKEN"
export DEMO_PASSWORD CLIENT_TOKEN COURIER_TOKEN PAYMENT_MOCK_LIMIT_EUROS PRICE_FLOOR_EUROS PUBLIC_URL="$public_url"

npm --prefix "$site_folder" run test:journey -- "$@"
