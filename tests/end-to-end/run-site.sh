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

# Le journal de la CD est public : GitHub y remplace ces valeurs par ***. Seulement sur GitHub : ailleurs, cette
# ligne serait la seule à les afficher.
hide_in_github_log() {
  if [ "${GITHUB_ACTIONS:-}" = true ]; then
    printf '::add-mask::%s\n' "$@"
  fi
}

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

deployments="$(cluster_kubectl get deployments --output=json)" ||
  refuse_start "Les services installés dans le cluster $GOODFOOD_MINIKUBE_PROFILE ne se lisent pas. La raison est juste au-dessus."
require_deployments customer-web catalog-service order-service saga-orchestrator payment-service delivery-service \
  spring-cloud-gateway keycloak
require_ready_pods customer-web saga-orchestrator payment-service delivery-service
require_mock_provider payment-service PAYMENT_PROVIDER \
  "Ce test n'accepte que « mock » : il choisit ses montants pour que ce simulateur accepte, puis refuse."
if [ -n "$(read_deployment notification-service .metadata.name)" ]; then
  require_ready_pods notification-service
  require_mock_provider notification-service NOTIFICATION_PROVIDER \
    "Ce test n'accepte que « mock » : il n'envoie aucun vrai e-mail."
fi
public_url="$(read_deployment_variable spring-cloud-gateway PUBLIC_URL)"
require_open_gateway

# Lus par le parcours dans son environnement : en argument, la liste des programmes du PC les montrerait.
DEMO_PASSWORD="$(cluster_kubectl get secret keycloak-demo-users --output=json |
  jq -r '.data.password | @base64d' | tr -d '\r')"
CLIENT_TOKEN="$(bash infra/keycloak/print-demo-token.sh demo-client)" || fail_login demo-client
COURIER_TOKEN="$(bash infra/keycloak/print-demo-token.sh demo-livreur)" || fail_login demo-livreur
hide_in_github_log "$DEMO_PASSWORD" "$CLIENT_TOKEN" "$COURIER_TOKEN"
export DEMO_PASSWORD CLIENT_TOKEN COURIER_TOKEN PAYMENT_MOCK_LIMIT_EUROS PRICE_FLOOR_EUROS PUBLIC_URL="$public_url"

npm --prefix "$site_folder" run test:journey -- "$@"
