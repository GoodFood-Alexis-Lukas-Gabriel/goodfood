# shellcheck shell=bash disable=SC2034,SC2154 # des variables passent de ce fichier au script qui le charge, et l'inverse
#
# Lire la carte et commander dans le GoodFood installé, par la gateway, comme le site.
#
# Fichier chargé avec `source`, jamais lancé. Le chargent : run.sh, run-site.sh et
# run-courier-app.sh, dans tests/end-to-end/, et run-failures.sh, dans tests/resilience/.
# Charger infra/startup-checks.sh avant lui.
#
# Remplies par le script qui le charge :
#   public_url       adresse de GoodFood, sans « / » à la fin (ou par require_goodfood_ready)
#   client_token     jeton d'un client (infra/keycloak/print-demo-token.sh)
#   logged_services  les services dont print_service_logs montre le journal
#   log_start        la valeur de $SECONDS d'où partent ces journaux

OPENING_TIMEOUT_SECONDS=15
OPENING_CHECK_SECONDS=3
ANSWER_TIMEOUT_SECONDS=12 # la gateway abandonne après 10 s, et le dit elle-même

# Au-delà, le Mock de paiement refuse (services/payment-service/README.md).
PAYMENT_MOCK_LIMIT_EUROS=100
# Celle d'Order, pour un même plat (OrderRules.cs#MaxQuantity).
ORDER_MAX_QUANTITY=20
# Même en quantité maximale, un plat à ce prix ou moins ne ferait pas refuser le paiement.
PRICE_FLOOR_EUROS=$((PAYMENT_MOCK_LIMIT_EUROS / ORDER_MAX_QUANTITY))

# Où livrer. À changer avant send_order, pour reconnaître une commande dans la liste du livreur.
delivery_street="8 place du Theatre"

line_break=$'\n'

# Refuse de partir si une commande ne peut pas aller jusqu'à sa livraison, ou si elle partait
# chez un vrai fournisseur. Remplit deployments, public_url et notification_is_installed.
require_goodfood_ready() {
  deployments="$(cluster_kubectl get deployments --output=json)" ||
    refuse_start "Les services installés dans le cluster $GOODFOOD_MINIKUBE_PROFILE ne se lisent pas. La raison est juste au-dessus."
  require_deployments catalog-service order-service saga-orchestrator payment-service delivery-service \
    spring-cloud-gateway keycloak
  require_ready_pods saga-orchestrator payment-service delivery-service
  require_mock_provider payment-service PAYMENT_PROVIDER \
    "Ce test n'accepte que « mock » : il choisit ses montants d'après ce que ce simulateur accepte ou refuse."
  notification_is_installed=false
  if [ -n "$(read_deployment notification-service .metadata.name)" ]; then
    notification_is_installed=true
    require_ready_pods notification-service
    require_mock_provider notification-service NOTIFICATION_PROVIDER \
      "Ce test n'accepte que « mock » : il n'envoie aucun vrai e-mail."
  fi
  public_url="$(read_deployment_variable spring-cloud-gateway PUBLIC_URL)"
  require_open_gateway
}

# Le mot de passe des comptes de démonstration.
read_demo_password() {
  cluster_kubectl get secret keycloak-demo-users --output=json | jq -r '.data.password | @base64d' | tr -d '\r'
}

# Le journal de la CD est public : GitHub y remplace ces valeurs par ***. Seulement sur GitHub :
# ailleurs, cette ligne serait la seule à les afficher.
hide_in_github_log() {
  if [ "${GITHUB_ACTIONS:-}" = true ]; then
    printf '::add-mask::%s\n' "$@"
  fi
}

# /readyz répond sans jeton.
require_open_gateway() {
  local deadline=$((SECONDS + OPENING_TIMEOUT_SECONDS))
  until [ "$(curl --silent --output /dev/null --write-out '%{http_code}' \
    --max-time "$OPENING_CHECK_SECONDS" "$public_url/readyz")" = 200 ]; do
    if [ "$SECONDS" -ge "$deadline" ]; then
      refuse_start "GoodFood ne répond pas à $public_url. Est-il ouvert ? Voir « Ouvrir GoodFood » dans infra/minikube/README.md."
    fi
    sleep 1
  done
}

# call_gateway <méthode> <chemin> [options de curl]
# Appelle GoodFood avec le compte du client.
call_gateway() {
  call_gateway_as "$client_token" "$@"
}

# call_gateway_as <jeton> <méthode> <chemin> [options de curl]
# Remplit answer_status, « 000 » quand personne ne répond, et answer_body. Ne s'arrête sur
# aucune réponse : à l'appelant de lire answer_status.
# Le jeton passe par l'entrée standard de curl : en argument, la liste des programmes du PC le
# montrerait.
call_gateway_as() {
  local token="$1" method="$2" path="$3" answer
  shift 3
  answer="$(printf 'Authorization: Bearer %s\n' "$token" |
    curl --silent --show-error --max-time "$ANSWER_TIMEOUT_SECONDS" --request "$method" --header @- \
      --write-out '\n%{http_code}' "$@" "$public_url$path")" || true
  answer_status="${answer##*"$line_break"}"
  answer_body="${answer%"$line_break"*}"
}

# read_answer <expression jq>
# Ne rend rien quand la dernière réponse n'est pas du JSON, ou n'a pas ce champ.
read_answer() {
  jq -r "$1 // empty" <<<"$answer_body" 2>/dev/null | tr -d '\r' || true
}

# Remplit restaurant_id, restaurant_name, menu_item_id, menu_item_name et menu_item_price :
# un plat disponible du premier restaurant, que le Mock accepte en un exemplaire et refuse en
# plus grand nombre. Rend 1 si aucun ne convient.
choose_menu_item() {
  local suitable_item="[.[] | select(.isAvailable
    and .price > $PRICE_FLOOR_EUROS and .price <= $PAYMENT_MOCK_LIMIT_EUROS)][0]"
  call_gateway GET /catalog/restaurants
  restaurant_id="$(read_answer '.[0].id')"
  restaurant_name="$(read_answer '.[0].name')"
  if [ -z "$restaurant_id" ]; then return 1; fi

  call_gateway GET "/catalog/restaurants/$restaurant_id/menu"
  menu_item_id="$(read_answer "$suitable_item.id")"
  menu_item_name="$(read_answer "$suitable_item.name")"
  menu_item_price="$(read_answer "$suitable_item.price")"
  if [ -z "$menu_item_id" ]; then return 1; fi
}

# send_order <Idempotency-Key> <quantité>
# Commande le plat choisi par choose_menu_item. answer_status dit la suite : 201, commande
# créée ; 200, clé déjà vue, et c'est la même commande qui revient.
# La clé sert aussi de X-Correlation-Id : chaque service l'écrit dans son journal.
send_order() {
  local idempotency_key="$1" quantity="$2" basket
  basket="$(jq -n --arg restaurant "$restaurant_id" --arg item "$menu_item_id" --argjson quantity "$quantity" \
    --arg street "$delivery_street" '{
    restaurantId: $restaurant,
    items: [{menuItemId: $item, quantity: $quantity}],
    deliveryAddress: {street: $street, postalCode: "59800", city: "Lille", country: "FR"}
  }' | tr -d '\r')"
  call_gateway POST /orders --header "Content-Type: application/json" \
    --header "Idempotency-Key: $idempotency_key" --header "X-Correlation-Id: $idempotency_key" \
    --data "$basket"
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

# read_service_log <chart>
# Seulement ce que le service a écrit depuis log_start, dans tous ses pods : la gateway en a
# deux au pic, et `logs deployment/…` n'en lirait qu'un. Un pod mort peut rester dans la liste,
# sans journal lisible : les autres suffisent. Rend 1 s'il n'y a rien à lire.
read_service_log() {
  local since pods pod any_log_read=false
  since="$((SECONDS - log_start + 1))s"
  pods="$(cluster_kubectl get pods --output=name \
    --selector="app.kubernetes.io/name=$1,app.kubernetes.io/component!=migration" | tr -d '\r')"
  if [ -z "$pods" ]; then return 1; fi
  for pod in $pods; do
    if cluster_kubectl logs "$pod" --since="$since"; then any_log_read=true; fi
  done
  "$any_log_read"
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
