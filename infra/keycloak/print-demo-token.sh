#!/usr/bin/env bash
# Affiche le jeton d'un compte de démonstration, pour appeler l'API depuis un terminal.
# GoodFood doit être ouvert (« Ouvrir GoodFood », infra/minikube/README.md).
#
#   client_token="$(bash infra/keycloak/print-demo-token.sh demo-client)"
#
# Se connecte comme le site : la page de Keycloak, le mot de passe, puis l'échange du
# code contre un jeton (code et PKCE). Le jeton vaut 5 minutes.
#
# La sortie standard ne porte que le jeton. Toujours la ranger dans une variable : qui a
# le jeton agit à la place de la personne.
set -euo pipefail

cd "$(dirname "$0")/../.."
# shellcheck source=../minikube/cluster-settings.sh
source infra/minikube/cluster-settings.sh
# shellcheck source=../startup-checks.sh
source infra/startup-checks.sh

CLIENT_ID=goodfood-web
ANSWER_TIMEOUT_SECONDS=10

readme_file=infra/keycloak/README.md

# read_gateway_variable <variable d'environnement>
read_gateway_variable() {
  jq -r --arg variable "$1" \
    '.spec.template.spec.containers[].env[] | select(.name == $variable) | .value' <<<"$gateway" | tr -d '\r'
}

# Le client HTTP de tout le script. Le fichier de cookies fait le lien entre la page de
# connexion et le mot de passe, comme dans un navigateur.
browse() {
  curl --silent --show-error --fail --max-time "$ANSWER_TIMEOUT_SECONDS" \
    --cookie "$cookies_file" --cookie-jar "$cookies_file" "$@"
}

if [ "$#" -ne 1 ]; then
  refuse_start "Usage : bash infra/keycloak/print-demo-token.sh <compte>. Les comptes sont dans $readme_file."
fi
account="$1"

require_tools infra/minikube/README.md minikube jq openssl curl
require_cluster_answering

gateway="$(cluster_kubectl get deployment "$GOODFOOD_RELEASE-spring-cloud-gateway" --ignore-not-found --output=json)"
if [ -z "$gateway" ]; then
  refuse_start "GoodFood n'est pas installé dans le cluster $GOODFOOD_MINIKUBE_PROFILE. L'installer : bash infra/minikube/deploy-goodfood.sh"
fi
keycloak_url="$(read_gateway_variable PUBLIC_URL)/realms/goodfood/protocol/openid-connect"
redirect_uri="$(read_gateway_variable WEB_ORIGIN)/"

cookies_file="$(mktemp)"
trap 'rm -f "$cookies_file"' EXIT

code_verifier="$(openssl rand -hex 32 | tr -d '\r')"
code_challenge="$(printf '%s' "$code_verifier" | openssl dgst -sha256 -binary | openssl base64 -A | tr '+/' '-_' | tr -d '=')"

if ! login_page="$(browse --get "$keycloak_url/auth" \
  --data client_id="$CLIENT_ID" --data response_type=code --data scope=openid \
  --data-urlencode redirect_uri="$redirect_uri" \
  --data code_challenge="$code_challenge" --data code_challenge_method=S256)"; then
  refuse_start "La page de connexion ne répond pas à $keycloak_url. GoodFood est-il ouvert ? Voir « Ouvrir GoodFood » dans infra/minikube/README.md."
fi
login_form_url="$(sed -n 's/.*<form[^>]* action="\([^"]*\)".*/\1/p' <<<"$login_page" | sed 's/&amp;/\&/g')"

# Le mot de passe passe par l'entrée standard : en argument, la liste des programmes du
# PC le montrerait.
address_after_login="$(cluster_kubectl get secret keycloak-demo-users --output=json |
  jq -j '.data.password | @base64d' |
  browse --output /dev/null --write-out '%{redirect_url}' \
    --data-urlencode username="$account" --data-urlencode password@- "$login_form_url")"
code="$(sed -n 's/.*[?&]code=\([^&]*\).*/\1/p' <<<"$address_after_login")"
if [ -z "$code" ]; then
  refuse_start "Keycloak a refusé le compte « $account ». Les comptes sont dans $readme_file."
fi

browse "$keycloak_url/token" \
  --data grant_type=authorization_code --data client_id="$CLIENT_ID" --data code="$code" \
  --data-urlencode redirect_uri="$redirect_uri" --data code_verifier="$code_verifier" |
  jq -r .access_token | tr -d '\r'
