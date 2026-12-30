#!/usr/bin/env bash
# Provoque des pannes dans le GoodFood installé, une par scène, et contrôle qu'il s'en remet :
# aucune commande perdue, aucune payée deux fois.
#
#   bash tests/resilience/run-failures.sh [scène]...
#
# Sans argument, joue toutes les scènes, celles d'ALL_SCENES. Ce que prouve chacune, et ce que
# l'essai laisse dans GoodFood : README.md, à côté.
#
# GoodFood doit être ouvert (« Ouvrir GoodFood », infra/minikube/README.md).
#
# Codes de sortie : 0 si toutes les scènes jouées sont vertes ; EXIT_PRECHECK_REFUSED
# (infra/startup-checks.sh) quand un contrôle de départ refuse, avant toute panne ; 130 après
# Ctrl-C, ou quand le terminal se ferme ; sinon 1.
set -euo pipefail

cd "$(dirname "$0")/../.."
# shellcheck source=../../infra/minikube/cluster-settings.sh
source infra/minikube/cluster-settings.sh
# shellcheck source=../../infra/startup-checks.sh
source infra/startup-checks.sh
# shellcheck source=../demo-orders.sh
source tests/demo-orders.sh

# keycloak en dernier : son retour déconnecte tout le monde.
ALL_SCENES="order-pod redelivery rabbitmq gateway exposure keycloak"
CLIENT_ACCOUNT=demo-client
GATEWAY=spring-cloud-gateway

RABBITMQ_POD=rabbitmq-0
# RabbitMQ ouvre ces deux ports sans les déclarer à Kubernetes.
RABBITMQ_CONSOLE_PORT=15672
RABBITMQ_METRICS_PORT=15692
SAGA_QUEUE=saga-orchestrator.events
# Le nom d'une copie de secours qui n'existe pas : tant que saga-db l'attend, ce que la Saga
# écrit est sur le disque, mais la base ne le lui confirme pas.
ABSENT_STANDBY=goodfood_failure_demo

# Sans Delivery, une commande payée reste PAID. Avec lui, elle ira plus loin : seuls ces deux
# statuts disent donc « pas payée ».
UNPAID_STATUSES="'PENDING_PAYMENT', 'CANCELLED'"

FLOW_ORDERS=20
STEADY_ANSWERS=5 # appels acceptés avant de provoquer la panne, puis après le retour
# Plus que le retour d'un pod, moins que les 300 s du jeton.
FLOW_LIMIT_SECONDS=240
# Après 30 s, la Saga n'attend plus sa base, et accuse réception (délai par défaut de Npgsql).
HOLD_LIMIT_SECONDS=20
POD_DEPARTURE_SECONDS=60
POD_RETURN_SECONDS=180
# Plus que les 90 s après lesquelles la Saga abandonne un paiement (décision D-28).
SETTLE_LIMIT_SECONDS=120

# Les réponses d'un flux. 000 : personne ne répond.
ACCEPTED='^20[01]$'
BROKEN='^(000|5..)$'

manual_repair="Voir « Remettre à la main » dans tests/resilience/README.md."

saga_db_held=false
keycloak_stopped=false
flow_pid=""
current_scene=""

report_failure() {
  scene_failures=$((scene_failures + 1))
  echo "ÉCHEC  $1" >&2
}

# check <constat, avec ses mesures> <test>...
check() {
  local finding="$1"
  shift
  if "$@"; then
    echo "ok     $finding"
  else
    report_failure "$finding"
  fi
}

scene_is_red() {
  [ "$scene_failures" -gt 0 ]
}

# read_pods <chart>
read_pods() {
  cluster_kubectl get pods --selector="app.kubernetes.io/name=$1" --output=json
}

# read_pod_uids <chart>
read_pod_uids() {
  read_pods "$1" | jq -r '[.items[].metadata.uid] | join(" ")' | tr -d '\r'
}

# kill_pods <chart>
# Rend la main quand les pods sont partis. Le délai d'une seconde coupe court à la pause d'Order
# avant son arrêt (shutdownDelaySeconds).
kill_pods() {
  cluster_kubectl delete pod --selector="app.kubernetes.io/name=$1" \
    --grace-period=1 --timeout="${POD_DEPARTURE_SECONDS}s" >/dev/null
}

# wait_for_new_pods <chart> <uid des anciens pods>
# Rend 1 quand un ancien pod est encore là, ou qu'un nouveau n'est pas prêt, au bout du délai.
# deletionTimestamp : un pod qui s'arrête se dit encore prêt. Après un essai coupé, son uid manque.
wait_for_new_pods() {
  local chart="$1" old_uids="$2" deadline=$((SECONDS + POD_RETURN_SECONDS))
  until [ "$(read_pods "$chart" | jq --arg old_uids "$old_uids" '
      [.items[] | (.metadata.uid | IN($old_uids | split(" ")[]) | not)
        and .metadata.deletionTimestamp == null
        and any(.status.conditions[]?; .type == "Ready" and .status == "True")]
      | length > 0 and all' | tr -d '\r')" = true ]; do
    if [ "$SECONDS" -ge "$deadline" ]; then return 1; fi
    sleep 1
  done
}

# read_pod_metric <pod> <port> <mesure> [<étiquettes, séparées par des espaces>]
# Additionne les lignes qui portent ces étiquettes. Une ligne absente vaut 0.
read_pod_metric() {
  MSYS_NO_PATHCONV=1 cluster_kubectl get --raw \
    "/api/v1/namespaces/$GOODFOOD_NAMESPACE/pods/$1:$2/proxy/metrics" |
    awk -v metric="$3" -v labels="${4:-}" '
      BEGIN { count = split(labels, expected, " ") }
      index($0, metric "{") == 1 {
        for (i = 1; i <= count; i++) if (!index($0, expected[i])) next
        sub(/^[^}]*[}] */, "")
        total += $1
      }
      END { print total + 0 }'
}

# read_queues <colonne>
# Jamais avant que RabbitMQ soit prêt : pendant son démarrage, cette commande le fait tomber.
read_queues() {
  cluster_kubectl exec "$RABBITMQ_POD" -- rabbitmqctl --silent list_queues name "$1" --formatter=json
}

# read_saga_queue <colonne>
# Le total pour la file de la Saga et sa file .retry, où un message attend un nouvel essai.
read_saga_queue() {
  read_queues "$1" | jq --arg queue "$SAGA_QUEUE" --arg column "$1" \
    '[.[] | select(.name == $queue or .name == $queue + ".retry")[$column]] | add' | tr -d '\r'
}

# `messages` compte aussi ceux que la Saga a reçus et n'a pas acquittés.
wait_for_empty_saga_queue() {
  local deadline=$((SECONDS + SETTLE_LIMIT_SECONDS))
  until [ "$(read_saga_queue messages 2>/dev/null)" = 0 ]; do
    if [ "$SECONDS" -ge "$deadline" ]; then
      report_failure "la file $SAGA_QUEUE n'est toujours pas vide après $SETTLE_LIMIT_SECONDS s"
      return
    fi
    sleep 1
  done
}

count_redelivered_messages() {
  read_pod_metric "$RABBITMQ_POD" "$RABBITMQ_METRICS_PORT" rabbitmq_global_messages_redelivered_total
}

# find_unread_queues <files>
# Celles de la liste qui n'ont pas de lecteur.
find_unread_queues() {
  read_queues consumers | jq -r --arg queues "$1" \
    '($queues | split(" ")) - [.[] | select(.consumers > 0).name] | join(" ")' | tr -d '\r'
}

# wait_for_queue_readers <files>
wait_for_queue_readers() {
  local queues="$1" unread_queues deadline=$((SECONDS + SETTLE_LIMIT_SECONDS))
  until unread_queues="$(find_unread_queues "$queues" 2>/dev/null)" && [ -z "$unread_queues" ]; do
    if [ "$SECONDS" -ge "$deadline" ]; then
      report_failure "toujours sans lecteur après $SETTLE_LIMIT_SECONDS s : ${unread_queues:-toutes les files, RabbitMQ ne répond pas}"
      return
    fi
    sleep 2
  done
  echo "ok     les mêmes files ont de nouveau un lecteur : $queues"
}

read_awaited_standby() {
  query_database saga-db "SHOW synchronous_standby_names"
}

# Rend ABSENT_STANDBY quand un essai tué net retient encore la base, en service ou seulement
# dans son fichier de réglages : tué entre les deux requêtes de hold_saga_db ou de
# release_saga_db, il n'a changé que l'un des deux.
read_left_standby() {
  query_database saga-db "
    SELECT setting FROM (
      SELECT current_setting('synchronous_standby_names') AS setting
      UNION SELECT setting FROM pg_file_settings WHERE name = 'synchronous_standby_names'
    ) AS settings
    WHERE setting = '$ABSENT_STANDBY'"
}

# Deux requêtes : ALTER SYSTEM est refusé dans la transaction que psql ouvre pour plusieurs
# ordres.
hold_saga_db() {
  local deadline=$((SECONDS + HOLD_LIMIT_SECONDS))
  saga_db_held=true
  query_database saga-db "ALTER SYSTEM SET synchronous_standby_names = '$ABSENT_STANDBY'" >/dev/null
  query_database saga-db "SELECT pg_reload_conf()" >/dev/null
  until [ "$(read_awaited_standby)" = "$ABSENT_STANDBY" ]; do
    if [ "$SECONDS" -ge "$deadline" ]; then
      echo "saga-db n'a pas pris son nouveau réglage." >&2
      return 1
    fi
    sleep 0.2
  done
  # Les processus de PostgreSQL ne relisent pas tous le réglage au même instant.
  sleep 1
}

release_saga_db() {
  query_database saga-db "ALTER SYSTEM RESET synchronous_standby_names" >/dev/null || return 1
  query_database saga-db "SELECT pg_reload_conf()" >/dev/null || return 1
  saga_db_held=false
}

# La Saga a écrit la commande, sa base ne le lui confirme pas, et RabbitMQ attend l'accusé de
# réception. Le verrou sur processed_messages écarte ses autres écritures, l'envoi des messages
# et la surveillance des délais.
saga_holds_message() {
  [ "$(query_database saga-db "
      SELECT count(*) FROM pg_stat_activity a JOIN pg_locks l ON l.pid = a.pid
      WHERE a.wait_event = 'SyncRep'
        AND l.relation = 'processed_messages'::regclass AND l.mode = 'RowExclusiveLock' AND l.granted")" = 1 ] &&
    [ "$(read_saga_queue messages_unacknowledged)" = 1 ]
}

# scale_keycloak <pods>
scale_keycloak() {
  cluster_kubectl scale "deployment/$GOODFOOD_RELEASE-keycloak" --replicas="$1" >/dev/null
}

stop_keycloak() {
  local uids deadline=$((SECONDS + POD_DEPARTURE_SECONDS))
  keycloak_stopped=true
  scale_keycloak 0
  until uids="$(read_pod_uids keycloak)" && [ -z "$uids" ]; do
    if [ "$SECONDS" -ge "$deadline" ]; then
      echo "Le pod de Keycloak est toujours là après $POD_DEPARTURE_SECONDS s." >&2
      return 1
    fi
    sleep 1
  done
}

# Un pod, comme dans son chart (infra/helm/charts/keycloak/templates/deployment.yaml).
start_keycloak() {
  scale_keycloak 1 || return 1
  keycloak_stopped=false
}

# Remplit client_token. Une fois par scène : un jeton dure 5 minutes.
sign_in() {
  client_token="$(bash infra/keycloak/print-demo-token.sh "$CLIENT_ACCOUNT")" ||
    report_failure "connexion de $CLIENT_ACCOUNT"
}

prepare_orders() {
  sign_in
  if ! scene_is_red && ! choose_menu_item; then
    report_failure "carte : aucun plat à commander, dernière réponse $answer_status. $answer_body"
  fi
}

# read_status_without_token <chemin>
read_status_without_token() {
  curl --silent --output /dev/null --write-out '%{http_code}' --max-time "$ANSWER_TIMEOUT_SECONDS" \
    "$public_url$1" || true
}

# Un flux envoie ses appels l'un après l'autre, en arrière-plan, et écrit une ligne par réponse
# dans flow_file : la seconde, l'appel et le code HTTP. Une réponse 4xx l'arrête : la panne n'y
# est pour rien, et renvoyer n'y changerait rien.

# Renvoie chaque commande avec la même clé jusqu'à ce qu'elle passe. Rend 1 si elles ne sont pas
# toutes passées.
keep_sending_orders() {
  local number=1 deadline=$((SECONDS + FLOW_LIMIT_SECONDS))
  while [ "$number" -le "$FLOW_ORDERS" ]; do
    if [ "$SECONDS" -ge "$deadline" ]; then return 1; fi
    send_order "$trial_id-$number" 1
    echo "$SECONDS $trial_id-$number $answer_status" >>"$flow_file"
    case "$answer_status" in
      200 | 201) number=$((number + 1)) ;;
      4??) return 1 ;;
    esac
    sleep 0.5
  done
}

# Ajoute à chaque ligne la seconde où l'appel est parti : pendant la coupure, il peut attendre
# longtemps. Les erreurs de curl ne s'affichent pas : il y en a alors une par appel.
keep_reading_restaurants() {
  local path=/catalog/restaurants deadline=$((SECONDS + FLOW_LIMIT_SECONDS)) asked_at
  while [ "$SECONDS" -lt "$deadline" ]; do
    asked_at="$SECONDS"
    call_gateway GET "$path" 2>/dev/null
    echo "$SECONDS $path $answer_status $asked_at" >>"$flow_file"
    case "$answer_status" in 4??) return 1 ;; esac
    sleep 0.5
  done
}

stop_flow() {
  if [ -n "$flow_pid" ]; then
    kill "$flow_pid" 2>/dev/null || true
    wait "$flow_pid" 2>/dev/null || true
    flow_pid=""
  fi
}

# count_answers <codes HTTP> [<après cette seconde> [<avant celle-ci>]]
count_answers() {
  awk -v codes="$1" -v after="${2:--1}" -v before="${3:-}" '
    $3 ~ codes && $1 > after && (before == "" || $1 < before) { count++ }
    END { print count + 0 }' "$flow_file"
}

# wait_for_steady_answers [<après cette seconde>]
# Rend 1 quand le flux s'arrête avant.
wait_for_steady_answers() {
  until [ "$(count_answers "$ACCEPTED" "${1:--1}")" -ge "$STEADY_ANSWERS" ]; do
    kill -0 "$flow_pid" 2>/dev/null || return 1
    sleep 0.2
  done
}

# Par exemple « 7 commandes sur 20 acceptées, dernière réponse 503 ».
describe_flow() {
  local last_status
  last_status="$(awk 'END { print $3 }' "$flow_file")"
  echo "$(count_answers "$ACCEPTED") $accepted_answers_label, dernière réponse ${last_status:-aucune}"
}

# break_during_flow <chart> <fonction du flux> <mots qui suivent le nombre de réponses acceptées>
# Lance le flux, tue le service pendant ce temps et attend son retour. Remplit pods_killed_at,
# pods_gone_at et pods_back_at. Le flux continue, sauf quand la scène est déjà au rouge.
break_during_flow() {
  local chart="$1" flow="$2" old_uids
  accepted_answers_label="$3"
  old_uids="$(read_pod_uids "$chart")"
  : >"$flow_file"
  "$flow" &
  flow_pid=$!

  if ! wait_for_steady_answers; then
    stop_flow
    report_failure "$(describe_flow), avant toute panne"
    return
  fi
  # Seuls les appels ratés après cette seconde viennent de la panne.
  pods_killed_at="$SECONDS"
  kill_pods "$chart"
  pods_gone_at="$SECONDS"
  if ! wait_for_new_pods "$chart" "$old_uids"; then
    stop_flow
    report_failure "$chart n'a pas de nouveau pod prêt après $POD_RETURN_SECONDS s ; $(describe_flow)"
    return
  fi
  pods_back_at="$SECONDS"
  echo "ok     $chart tué, nouveau pod prêt en $((pods_back_at - pods_killed_at)) s"
}

# break_during_orders <chart>
break_during_orders() {
  local flow_code=0
  break_during_flow "$1" keep_sending_orders "commandes sur $FLOW_ORDERS acceptées"
  if scene_is_red; then return; fi
  wait "$flow_pid" || flow_code=$?
  flow_pid=""
  if [ "$flow_code" -ne 0 ]; then
    report_failure "$(describe_flow)"
  fi
}

# Les commandes de la scène : toutes, sans les doubles, puis celles qui sont payées.
count_stored_orders() {
  query_database order-db "
    SELECT count(*), count(DISTINCT idempotency_key),
           count(*) FILTER (WHERE status NOT IN ($UNPAID_STATUSES))
    FROM orders WHERE idempotency_key LIKE '$trial_id-%'"
}

# wait_for_paid_orders <nombre>
# Une lecture manquée ne compte pas, et son erreur ne s'affiche pas : l'appelant relit ensuite
# la même base.
wait_for_paid_orders() {
  local expected_counts="$1 $1 $1" deadline=$((SECONDS + SETTLE_LIMIT_SECONDS))
  until [ "$(count_stored_orders 2>/dev/null)" = "$expected_counts" ] || [ "$SECONDS" -ge "$deadline" ]; do
    sleep 2
  done
}

# check_paid_orders <nombre>
check_paid_orders() {
  local requested="$1" counts stored paid
  wait_for_paid_orders "$requested"
  counts="$(count_stored_orders)"
  read -r stored _ paid <<<"$counts"
  check "$requested demandées, $stored en base, $paid payées" [ "$counts" = "$requested $requested $requested" ]
}

play_order_pod() {
  local refused_orders unsent_messages
  echo "Order est tué pendant que $FLOW_ORDERS commandes partent"
  prepare_orders
  if scene_is_red; then return; fi
  break_during_orders order-service
  if scene_is_red; then return; fi

  refused_orders="$(count_answers "$BROKEN" "$pods_killed_at")"
  check "$refused_orders envois refusés par la panne, puis renvoyés avec la même clé" [ "$refused_orders" -gt 0 ]
  check_paid_orders "$FLOW_ORDERS"
  unsent_messages="$(query_database order-db "
    SELECT count(*) FROM outbox_messages m JOIN orders o ON o.id = m.order_id
    WHERE o.idempotency_key LIKE '$trial_id-%' AND m.published_at IS NULL")"
  check "messages d'Order restés à envoyer : $unsent_messages" [ "$unsent_messages" = 0 ]
}

play_redelivery() {
  local old_uids redelivered_before redelivered_after order_id ordered_at killed_at waited_seconds
  local new_pod metrics_port applied already_done payment_requests payments order_status
  echo "la Saga meurt après avoir écrit, avant d'avoir accusé réception"
  # Un autre message retenu avec la base ferait tuer la Saga au mauvais moment.
  wait_for_empty_saga_queue
  if scene_is_red; then return; fi
  check "la Saga lit sa file" [ "$(read_saga_queue consumers)" -gt 0 ]
  prepare_orders
  if scene_is_red; then return; fi
  old_uids="$(read_pod_uids saga-orchestrator)"
  redelivered_before="$(count_redelivered_messages)"

  hold_saga_db
  send_order "$trial_id-redelivery" 1
  ordered_at="$SECONDS"
  order_id="$(read_answer .id)"
  if [ "$answer_status" != 201 ] || [ -z "$order_id" ]; then
    release_saga_db
    report_failure "commande : 201 et un identifiant attendus, réponse $answer_status. $answer_body"
    return
  fi
  until saga_holds_message 2>/dev/null || [ $((SECONDS - ordered_at)) -gt "$HOLD_LIMIT_SECONDS" ]; do
    sleep 0.2
  done
  waited_seconds=$((SECONDS - ordered_at))
  if [ "$waited_seconds" -gt "$HOLD_LIMIT_SECONDS" ]; then
    release_saga_db
    report_failure "trop lent : $waited_seconds s, $HOLD_LIMIT_SECONDS au plus ; relancer la scène"
    return
  fi
  echo "ok     commande $order_id passée, reçue par la Saga : écrite, pas acquittée"

  killed_at="$SECONDS"
  kill_pods saga-orchestrator
  release_saga_db
  if ! wait_for_new_pods saga-orchestrator "$old_uids"; then
    report_failure "la Saga n'a pas de nouveau pod prêt après $POD_RETURN_SECONDS s"
    return
  fi
  echo "ok     Saga tuée $waited_seconds s après la commande, nouveau pod prêt en $((SECONDS - killed_at)) s"
  wait_for_paid_orders 1
  wait_for_empty_saga_queue

  redelivered_after="$(count_redelivered_messages)"
  check "RabbitMQ a relivré le message : +$((redelivered_after - redelivered_before))" \
    [ $((redelivered_after - redelivered_before)) -eq 1 ]

  # Ces compteurs partent de zéro avec le pod.
  read -r new_pod metrics_port <<<"$(read_pods saga-orchestrator | jq -r '
    .items[0] | "\(.metadata.name) \(.spec.containers[].ports[]? | select(.name == "management").containerPort)"' | tr -d '\r')"
  applied="$(read_pod_metric "$new_pod" "$metrics_port" goodfood_messages_handled_total \
    'event_type="OrderPlaced" outcome="applied"')"
  already_done="$(read_pod_metric "$new_pod" "$metrics_port" goodfood_messages_handled_total \
    'event_type="OrderPlaced" outcome="already_done"')"
  check "le nouveau pod l'a reconnu : $applied appliqué, $already_done déjà fait" [ "$applied $already_done" = "0 1" ]

  # DISTINCT : un nouvel essai de la Saga renvoie la même demande, avec le même event_id.
  payment_requests="$(query_database saga-db "
    SELECT count(DISTINCT event_id) FROM outbox_messages
    WHERE order_id = '$order_id' AND event_type = 'InitiatePayment'")"
  payments="$(query_database payment-db "SELECT status FROM payments WHERE order_id = '$order_id'")"
  order_status="$(query_database order-db "SELECT status FROM orders WHERE id = '$order_id'")"
  if [ "$payment_requests" = 1 ] && [ "$payments" = AUTHORIZED ] && [ "$(count_stored_orders)" = "1 1 1" ]; then
    echo "ok     un seul paiement demandé, un seul accepté ; commande $order_status"
  else
    report_failure "paiements demandés : $payment_requests, réponse de Payment : ${payments:-aucune} ; commande $order_status"
  fi
}

play_rabbitmq() {
  local queues refused_orders accepted_orders
  echo "RabbitMQ est tué pendant que $FLOW_ORDERS commandes partent"
  prepare_orders
  if scene_is_red; then return; fi
  queues="$(read_queues consumers | jq -r '[.[] | select(.consumers > 0).name] | sort | join(" ")' | tr -d '\r')"
  break_during_orders rabbitmq
  if scene_is_red; then return; fi

  refused_orders="$(count_answers "$BROKEN")"
  check "envois refusés : $refused_orders" [ "$refused_orders" -eq 0 ]
  accepted_orders="$(count_answers "$ACCEPTED" "$pods_gone_at" "$pods_back_at")"
  check "$accepted_orders commandes acceptées sans RabbitMQ" [ "$accepted_orders" -gt 0 ]
  wait_for_queue_readers "$queues"
  check_paid_orders "$FLOW_ORDERS"
}

play_gateway() {
  local failed_calls outage_seconds
  echo "la gateway est tuée pendant qu'un client lit la liste des restaurants"
  sign_in
  if scene_is_red; then return; fi
  break_during_flow "$GATEWAY" keep_reading_restaurants "appels réussis"
  if scene_is_red; then return; fi
  if ! wait_for_steady_answers "$pods_back_at"; then
    report_failure "GoodFood ne répond pas de nouveau ; $(describe_flow)"
  fi
  stop_flow
  if scene_is_red; then return; fi

  failed_calls="$(count_answers "$BROKEN" "$pods_killed_at")"
  # Elle commence au départ du premier de ces appels ratés, jamais avant l'arrêt, et finit au
  # premier appel réussi après le dernier raté.
  outage_seconds="$(awk -v broken="$BROKEN" -v killed_at="$pods_killed_at" '
    $1 <= killed_at { next }
    $3 ~ broken { if (!failures++) down_since = ($4 > killed_at ? $4 : killed_at); is_down = 1; next }
    is_down { back_at = $1; is_down = 0 }
    END { print back_at - down_since }' "$flow_file")"
  check "$failed_calls appels ratés, GoodFood coupé pendant $outage_seconds s, puis de retour" [ "$failed_calls" -gt 0 ]
}

# probe_node_ports <adresse du nœud> <port>...
# Écrit « <port> ouvert » ou « <port> fermé ». Le conteneur est sur le réseau Docker du nœud,
# hors du cluster : sur le PC lui-même, l'adresse du nœud ne répond pas avec Docker rootless ni
# avec Docker Desktop. Son image est celle du nœud, donc déjà là.
probe_node_ports() {
  local node_image
  node_image="$(docker inspect --format '{{.Image}}' "$GOODFOOD_MINIKUBE_PROFILE" | tr -d '\r')"
  docker run --rm --interactive --pull=never --network "$GOODFOOD_MINIKUBE_PROFILE" \
    --entrypoint bash "$node_image" -s -- "$@" <<'PROBE'
node_ip="$1"
shift
for port in "$@"; do
  if timeout 2 bash -c "</dev/tcp/$node_ip/$port" 2>/dev/null; then echo "$port ouvert"; else echo "$port fermé"; fi
done
PROBE
}

play_exposure() {
  local services pods exposed_services ingresses host_pods node_ip gateway_port other_ports probe open_ports
  local console_without_token
  echo "de l'extérieur du cluster, seule la gateway répond"
  sign_in
  if scene_is_red; then return; fi
  services="$(cluster_kubectl get services --output=json)"
  pods="$(cluster_kubectl get pods --output=json)"

  exposed_services="$(jq -r '[.items[]
    | select(.spec.type != "ClusterIP" or (.spec.externalIPs // []) != [])
    | "\(.metadata.name) \(.spec.type)"] | join(", ")' <<<"$services" | tr -d '\r')"
  check "ouvert par Kubernetes : ${exposed_services:-rien}" [ "$exposed_services" = "$GOODFOOD_GATEWAY_SERVICE LoadBalancer" ]
  ingresses="$(cluster_kubectl get ingress --output=name)"
  host_pods="$(jq -r '[.items[]
    | select(.spec.hostNetwork == true or ([.spec.containers[].ports[]?.hostPort] | any)).metadata.name]
    | join(", ")' <<<"$pods" | tr -d '\r')"
  check "Ingress : ${ingresses:-aucun} ; pods ouverts sur le nœud : ${host_pods:-aucun}" [ -z "$ingresses$host_pods" ]

  node_ip="$(minikube ip -p "$GOODFOOD_MINIKUBE_PROFILE" | tr -d '\r')"
  gateway_port="$(jq -r --arg gateway "$GOODFOOD_GATEWAY_SERVICE" \
    '.items[] | select(.metadata.name == $gateway).spec.ports[0].nodePort' <<<"$services" | tr -d '\r')"
  other_ports="$RABBITMQ_CONSOLE_PORT $RABBITMQ_METRICS_PORT $(jq -rs --arg gateway "$GOODFOOD_GATEWAY_SERVICE" '
    [.[].items[]
      | (.spec.containers[]?.ports[]?.containerPort),
        (.spec.ports[]?.port),
        (select(.metadata.name != $gateway).spec.ports[]?.nodePort // empty)]
    | unique | join(" ")' <<<"$pods$services" | tr -d '\r')"
  # shellcheck disable=SC2086 # un argument par port
  probe="$(probe_node_ports "$node_ip" "$gateway_port" $other_ports)"
  open_ports="$(awk -v gateway_port="$gateway_port" '
    $1 != gateway_port && $2 == "ouvert" { ports = ports " " $1 }
    END { print substr(ports, 2) }' <<<"$probe")"
  case "$probe" in
    "$gateway_port ouvert"*)
      check "sur le nœud, la gateway répond ; frappé aussi : $other_ports ; ouverts : ${open_ports:-aucun}" [ -z "$open_ports" ] ;;
    *) report_failure "la gateway ne répond pas sur $node_ip:$gateway_port, les refus suivants ne prouvent rien" ;;
  esac

  console_without_token="$(read_status_without_token /admin/)"
  call_gateway GET /admin/
  check "console de Keycloak par la gateway : $console_without_token sans jeton, $answer_status avec" \
    [ "$console_without_token $answer_status" = "401 404" ]
}

play_keycloak() {
  local old_uids login_status
  echo "Keycloak est arrêté : qui est connecté commande encore, personne d'autre ne se connecte"
  prepare_orders
  if scene_is_red; then return; fi
  # Fait lire ses clés à chaque service, neuf depuis une scène d'avant.
  send_order "$trial_id-before" 1
  check "commande d'avant la panne : $answer_status" [ "$answer_status" = 201 ]
  if scene_is_red; then return; fi

  old_uids="$(read_pod_uids keycloak)"
  stop_keycloak
  send_order "$trial_id-during" 1
  check "Keycloak arrêté, commande avec le jeton d'avant : $answer_status" [ "$answer_status" = 201 ]
  login_status="$(read_status_without_token /realms/goodfood/protocol/openid-connect/auth)"
  check "Keycloak arrêté, page de connexion : $login_status" [ "$login_status" = 503 ]
  check_paid_orders 2

  start_keycloak
  if ! wait_for_new_pods keycloak "$old_uids"; then
    report_failure "Keycloak n'a pas de nouveau pod prêt après $POD_RETURN_SECONDS s"
    return
  fi
  sign_in
  if [ -n "$client_token" ]; then
    echo "ok     Keycloak de retour, connexion de $CLIENT_ACCOUNT"
  fi
}

print_rabbitmq_alerts() {
  printf '\n--- %s, ses alertes pendant ce test\n' "$RABBITMQ_POD"
  cluster_kubectl logs "$RABBITMQ_POD" --since="$((SECONDS - log_start + 1))s" | awk '/\[(warning|error)\]/'
}

print_unpaid_orders() {
  printf '\n--- commandes pas payées\n'
  query_database order-db "
    SELECT id, status FROM orders
    WHERE idempotency_key LIKE '$trial_id-%' AND status IN ($UNPAID_STATUSES) ORDER BY created_at"
}

# Tout de suite, car la scène suivante recrée des pods, et la CD jette le cluster.
print_scene_details() {
  case "$current_scene" in
    exposure) logged_services="" ;;
    gateway) logged_services="$GATEWAY" ;;
    *) logged_services="order-service saga-orchestrator payment-service" ;;
  esac
  echo
  print_service_logs
  case "$current_scene" in order-pod | redelivery | rabbitmq) print_rabbitmq_alerts ;; esac
  case "$current_scene" in order-pod | rabbitmq) print_unpaid_orders ;; esac
}

# Ce qui bloque GoodFood d'abord. Un geste raté n'empêche pas les suivants.
restore_cluster() {
  local exit_code=$?
  # Un second signal couperait la remise en état : un autre Ctrl-C, ou le deuxième SIGHUP d'un
  # terminal qui se ferme.
  trap '' INT TERM HUP
  if [ "$saga_db_held" = true ]; then
    release_saga_db || echo "saga-db n'est pas rendue. $manual_repair" >&2
  fi
  if [ "$keycloak_stopped" = true ]; then
    start_keycloak || echo "Keycloak est resté arrêté. $manual_repair" >&2
  fi
  stop_flow
  if [ -n "$current_scene" ] && [ "$exit_code" -ne 130 ]; then
    print_scene_details >&2 || true
    printf '\n%s\n' "Essai au rouge : arrêté pendant la scène $current_scene. La raison est plus haut." >&2
    exit_code=1
  fi
  rm -rf "$work_dir"
  exit "$exit_code"
}

fail_repair() {
  echo "Essai au rouge : $1" >&2
  exit 1
}

# Un essai tué net n'a rien remis en état.
repair_previous_trial() {
  local chart
  if [ -n "$left_standby" ]; then
    release_saga_db || fail_repair "saga-db n'est pas rendue. $manual_repair"
    echo "Réparé : saga-db, retenue par un essai coupé, est rendue."
  fi
  if [ "$(read_deployment keycloak .spec.replicas)" = 0 ]; then
    start_keycloak || fail_repair "Keycloak est resté arrêté. $manual_repair"
    echo "Réparé : Keycloak, arrêté par un essai coupé, redémarre."
  fi
  for chart in keycloak rabbitmq; do
    wait_for_new_pods "$chart" "" ||
      fail_repair "$chart n'a aucun pod prêt après $POD_RETURN_SECONDS s."
  done
}

scenes="${*:-$ALL_SCENES}"
for scene in $scenes; do
  case " $ALL_SCENES " in
    *" $scene "*) ;;
    *) refuse_start "« $scene » n'est pas une scène. Scènes : $ALL_SCENES." ;;
  esac
done

readme_file=infra/minikube/README.md
require_tools "$readme_file" minikube docker jq curl openssl
require_docker_answering "$readme_file"
require_cluster_answering

deployments="$(cluster_kubectl get deployments --output=json)" ||
  refuse_start "Les services installés dans le cluster $GOODFOOD_MINIKUBE_PROFILE ne se lisent pas. La raison est juste au-dessus."
services_with_pods="catalog-service order-service saga-orchestrator payment-service notification-service $GATEWAY"
# shellcheck disable=SC2086 # un argument par service
require_deployments $services_with_pods keycloak
# Sans Keycloak : un essai coupé a pu le laisser arrêté.
# shellcheck disable=SC2086 # un argument par service
require_ready_pods $services_with_pods
mock_only_reason="Ces scènes n'acceptent que « mock » : elles passent des dizaines de commandes, qui appelleraient un vrai fournisseur."
require_mock_provider notification-service NOTIFICATION_PROVIDER "$mock_only_reason"
require_mock_provider payment-service PAYMENT_PROVIDER "$mock_only_reason"
public_url="$(read_deployment_variable "$GATEWAY" PUBLIC_URL)"
require_open_gateway
left_standby="$(read_left_standby)" ||
  refuse_start "Impossible de savoir si un essai coupé retient encore saga-db. La raison est juste au-dessus."

repair_previous_trial

work_dir="$(mktemp -d)"
flow_file="$work_dir/flow.txt"
trap restore_cluster EXIT
# Sans cette ligne, le code lu dans restore_cluster ne dit pas toujours que c'est un Ctrl-C, et
# le deuxième SIGHUP peut tuer le script avant que restore_cluster l'ignore.
trap 'exit 130' INT HUP

red_scenes=""
# Chaque scène s'appelle sans `||` ni `if` : Bash y ignorerait les commandes ratées.
for scene in $scenes; do
  current_scene="$scene"
  scene_failures=0
  log_start="$SECONDS"
  trial_id="$scene-$(openssl rand -hex 8 | tr -d '\r')"
  printf '\n== %s : ' "$scene"
  case "$scene" in
    order-pod) play_order_pod ;;
    redelivery) play_redelivery ;;
    rabbitmq) play_rabbitmq ;;
    gateway) play_gateway ;;
    exposure) play_exposure ;;
    keycloak) play_keycloak ;;
  esac
  if scene_is_red; then
    print_scene_details >&2 || true
    red_scenes="$red_scenes $scene"
  fi
  current_scene=""
done

echo
if [ -n "$red_scenes" ]; then
  echo "Essai au rouge :$red_scenes." >&2
  exit 1
fi
echo "Essai au vert."
