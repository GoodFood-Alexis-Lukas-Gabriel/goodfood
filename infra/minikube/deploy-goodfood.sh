#!/usr/bin/env bash
# Installe GoodFood dans le cluster Minikube avec Helm, en deux releases l'une
# après l'autre : les bases et RabbitMQ (infra/data), puis tous les services de la
# branche (infra/helm). Attend ensuite que chaque service lise sa file RabbitMQ, puis
# affiche les images installées et, si la gateway est là, la commande qui ouvre
# GoodFood. Les postes de l'équipe et la CD lancent ce même script.
#
#   bash infra/minikube/deploy-goodfood.sh [--build <service>]... [options de Helm]
#
# Deux releases, parce que la migration d'un service part avant tout le reste de
# la sienne : sa base doit déjà répondre (décision D-35 de docs/livret-scrum.md).
#
# Chaque service prend l'image que la CD a publiée pour le dernier commit de dev
# contenu dans la branche. --build la remplace par une image construite sur le
# poste, pour essayer son propre travail. Les options de Helm, par exemple --set,
# vont à la release des services.
#
# Lu dans l'environnement :
#   GOODFOOD_ENVIRONMENT   ajoute le fichier values-<valeur>.yaml des charts qui en
#                          ont un
#   GOODFOOD_IMAGE_TAG     étiquette à installer pour toutes nos images publiées,
#                          sous la forme sha-<commit> : avec une étiquette qui bouge,
#                          comme dev, Helm garderait l'ancien pod
#   GHCR_USER, GHCR_TOKEN  compte GitHub et jeton pour télécharger ces images ;
#                          sinon, le script les demande au clavier. Lus seulement
#                          quand le cluster ne les a pas déjà
#   MAILJET_API_KEY, MAILJET_API_SECRET, MAILJET_SENDER, MAILJET_DEMO_RECIPIENT
#                          pour que Notification Service envoie de vrais e-mails,
#                          avec --set notification-service.email.provider=mailjet :
#                          les quatre, ou aucune. Lues seulement quand le cluster ne
#                          les a pas déjà
#   STRIPE_API_KEY, STRIPE_WEBHOOK_SECRET
#                          pour que Payment passe par Stripe en mode test, avec
#                          --set payment-service.payment.provider=stripe : les deux,
#                          ou aucune. Contrôlées à chaque lancement, gardées
#                          seulement quand le cluster ne les a pas déjà
#
# Les contrôles de départ passent tous avant le premier changement. Un refus sort
# avec le code EXIT_PRECHECK_REFUSED, défini dans infra/startup-checks.sh ; une
# installation qui échoue, avec le code de Helm ; une file restée sans lecteur, avec
# le code 1.
set -euo pipefail

# Les chemins partent de la racine du dépôt, ceux de detect-modules.sh compris.
cd "$(dirname "$0")/../.."
settings_file=infra/minikube/cluster-settings.sh
readme_file=infra/minikube/README.md
# shellcheck source=cluster-settings.sh
source "$settings_file"
# shellcheck source=../startup-checks.sh
source infra/startup-checks.sh

IMAGE_PULL_SECRET=ghcr-pull
MAILJET_SECRET=notification-mailjet
STRIPE_SECRET=payment-stripe
RABBITMQ_POD=rabbitmq-0
# De quoi réessayer plusieurs fois : les services le font toutes les 5 secondes.
QUEUE_READER_TIMEOUT_SECONDS=60
# Le plus long arrêt permis à un pod qui lit une file : celui de Payment
# (terminationGracePeriodSeconds, dans son chart).
REPLACED_PODS_TIMEOUT_SECONDS=60

# localhost/ : sans nom de registre, Kubernetes chercherait l'image sur Docker Hub.
LOCAL_IMAGE_REPOSITORY=localhost/goodfood
# Une étiquette neuve à chaque lancement : sous la même, Helm ne verrait aucun
# changement et garderait l'ancien pod.
LOCAL_IMAGE_TAG="local-$(date +%Y%m%d-%H%M%S)"

# Chaque commande qui vise le cluster passe par cette fonction ou par cluster_kubectl
# (infra/startup-checks.sh), qui nomment le contexte et le namespace : le script ne
# dépend pas du contexte courant.
cluster_helm() {
  helm --kube-context "$GOODFOOD_MINIKUBE_PROFILE" --namespace "$GOODFOOD_NAMESPACE" "$@"
}

# contains_word <mots séparés par des espaces> <mot>
contains_word() {
  case " $1 " in
    *" $2 "*) return 0 ;;
    *) return 1 ;;
  esac
}

# build_command <services>, suivis ou non d'options de Helm
# La commande qui construit ces services, à montrer dans un refus. Les options de
# Helm n'y sont pas reprises.
build_command() {
  local word
  printf 'bash %s' "$0"
  for word in $1; do
    case "$word" in
      --build) continue ;;
      -*) break ;;
    esac
    printf ' --build %s' "$word"
  done
}

require_pinned_helm() {
  local expected_version="v$GOODFOOD_HELM_VERSION"
  local found_version
  if ! found_version="$(helm version --template '{{.Version}}')"; then
    refuse_start "helm ne donne pas sa version (helm version)."
  fi
  require_pinned_version helm "$found_version" "$expected_version" "$settings_file" \
    "https://github.com/helm/helm/releases/tag/$expected_version"
}

# Dossier du service, s'il a une image : la CD et ce script ne construisent que
# les modules que detect-modules.sh reconnaît, avec un Dockerfile.
# Le `tr` de chaque lecture de jq : sous Git Bash, un jq.exe natif finit ses
# lignes par CRLF.
module_path_of() {
  jq -r --arg service "$1" '.[] | select(.name == $service and .dockerfile) | .path' \
    <<<"$detected_modules" | tr -d '\r'
}

# Le dépôt a un dossier de ce nom à construire. infra/ ne compte pas : son
# dossier keycloak/ n'a rien à construire, l'image de Keycloak est publique.
has_module_directory() {
  [ -n "$(find . -mindepth 2 -maxdepth 2 -type d -name "$1" ! -path './infra/*')" ]
}

# Remplit published_tag, l'étiquette des images déjà publiées
# (.github/workflows/cd.yml, « Image name and tags »), et dit d'où elle vient.
# Sans GOODFOOD_IMAGE_TAG, remplit aussi dev_commit.
choose_published_tag() {
  if [ -n "${GOODFOOD_IMAGE_TAG:-}" ]; then
    published_tag="$GOODFOOD_IMAGE_TAG"
    published_origin="étiquette de GOODFOOD_IMAGE_TAG"
    return
  fi
  if ! dev_commit="$(git merge-base HEAD origin/dev)"; then
    refuse_start "Impossible de savoir de quel commit de dev part la branche. Récupérer dev : git fetch origin dev"
  fi
  published_tag="sha-$dev_commit"
  published_origin="image de dev"
}

# Ce que la branche ou le dossier de travail change dans un module depuis dev.
# Un .md retouché ne change pas l'image.
changes_since_dev() {
  git diff --name-only "$dev_commit" -- "$1" ':(exclude)*.md'
  git ls-files --others --exclude-standard -- "$1" ':(exclude)*.md'
}

# Range chaque service qui a un chart dans published_services ou, si dev ne l'a pas
# encore, dans unpublished_services. Ceux de --build n'y entrent pas : la fonction
# vérifie seulement qu'on peut les construire. Remplit aussi modified_services, les
# services que la branche modifie mais dont l'image de dev va tourner.
choose_images() {
  local chart service module_path

  for service in $services_to_build; do
    if [ ! -d "infra/helm/charts/$service" ]; then
      refuse_start "--build $service : pas de chart de ce nom dans infra/helm/charts/."
    fi
  done
  if ! detected_modules="$(bash .github/scripts/detect-modules.sh)"; then
    refuse_start "Les modules du dépôt ne se lisent pas (.github/scripts/detect-modules.sh)."
  fi
  choose_published_tag

  for chart in infra/helm/charts/*/; do
    if [ ! -d "$chart" ]; then
      continue # aucun chart : le motif est resté tel quel
    fi
    service="$(basename "$chart")"
    module_path="$(module_path_of "$service")"
    if [ -z "$module_path" ]; then
      if has_module_directory "$service" || contains_word "$services_to_build" "$service"; then
        refuse_start "$service a un chart, mais ni la CD ni ce script ne savent construire son image :
.github/scripts/detect-modules.sh n'y trouve pas à la fois un Dockerfile et un fichier de build qu'il connaît."
      fi
      continue # un chart sans module du dépôt, comme Keycloak, porte sa propre image
    fi

    if contains_word "$services_to_build" "$service"; then
      continue
    elif [ -n "$dev_commit" ] && ! git cat-file -e "$dev_commit:$module_path/Dockerfile" 2>/dev/null; then
      unpublished_services="$unpublished_services $service"
    else
      published_services="$published_services $service"
      if [ -n "$dev_commit" ] && [ -n "$(changes_since_dev "$module_path")" ]; then
        modified_services="$modified_services $service"
      fi
    fi
  done
}

# Sans ce refus, Helm attendrait cinq minutes une image qui n'existe pas.
require_published_images() {
  if [ -n "$unpublished_services" ]; then
    refuse_start "Pas encore dans dev, donc sans image publiée :$unpublished_services.
À construire sur ce poste : $(build_command "$services_to_build $unpublished_services")"
  fi
}

require_environment_values() {
  local values_file="values-${GOODFOOD_ENVIRONMENT:-}.yaml"
  if [ -n "${GOODFOOD_ENVIRONMENT:-}" ] &&
    [ ! -f "infra/data/$values_file" ] && [ ! -f "infra/helm/$values_file" ]; then
    refuse_start "GOODFOOD_ENVIRONMENT=$GOODFOOD_ENVIRONMENT : aucun fichier $values_file dans infra/data/ ni dans infra/helm/."
  fi
}

secret_exists() {
  [ -n "$(cluster_kubectl get secret "$1" --ignore-not-found --output=name)" ]
}

# create_secret <nom> [type], avec {"clé": "valeur"} sur son entrée : la valeur ne
# passe ni par un argument, ni par un journal. `create` refuse de remplacer un
# Secret qui existe.
create_secret() {
  jq --arg name "$1" --arg type "${2:-Opaque}" \
    '{apiVersion: "v1", kind: "Secret", metadata: {name: $name}, type: $type, stringData: .}' |
    cluster_kubectl create -f -
}

# Demande le compte et le jeton avant tout changement, et seulement si le cluster
# ne les a pas déjà.
require_ghcr_credentials() {
  if secret_exists "$IMAGE_PULL_SECRET"; then
    if [ -n "${GHCR_TOKEN:-}" ]; then
      echo "GHCR_TOKEN n'est pas lu : le cluster a déjà un jeton. Pour en changer : « Le jeton GitHub » dans $readme_file."
    fi
    return
  fi
  if [ -z "${GHCR_USER:-}" ] || [ -z "${GHCR_TOKEN:-}" ]; then
    if [ ! -t 0 ]; then
      refuse_start "Nos images sont privées, et personne ne peut taper le jeton ici : donner GHCR_USER et GHCR_TOKEN dans l'environnement."
    fi
    echo "Nos images sont privées : il faut un compte GitHub de l'équipe et un jeton read:packages (« Déployer » dans $readme_file)."
    # `|| true` : une saisie coupée (Ctrl-D) finit dans le refus qui suit.
    read -r -p "Compte GitHub : " GHCR_USER || true
    read -r -s -p "Jeton (il ne s'affiche pas) : " GHCR_TOKEN || true
    echo
    if [ -z "$GHCR_USER" ] || [ -z "$GHCR_TOKEN" ]; then
      refuse_start "Compte ou jeton vide."
    fi
  fi
}

# Payment refuse aussi une clé réelle, mais seulement à son démarrage : elle serait
# déjà dans le cluster. Aucun refus n'affiche la valeur reçue.
require_stripe_test_values() {
  local not_a_test_key="STRIPE_API_KEY n'est pas une clé secrète de test (sk_test_… ou rk_test_…)."
  case "${STRIPE_API_KEY:-}" in
    "" | sk_test_* | rk_test_*) ;;
    sk_live_* | rk_live_*)
      refuse_start "$not_a_test_key
Une clé réelle ne se met jamais dans ce projet."
      ;;
    *) refuse_start "$not_a_test_key" ;;
  esac
  case "${STRIPE_WEBHOOK_SECRET:-}" in
    "" | whsec_*) ;;
    *) refuse_start "STRIPE_WEBHOOK_SECRET n'est pas un secret de webhook Stripe (whsec_…)." ;;
  esac
}

# require_provider_values <Secret> <option de Helm> <section du README> <variables> [options reçues]
# Refuse une partie seulement des valeurs d'un prestataire, et ce prestataire demandé
# sans elles : Helm attendrait cinq minutes un pod à qui son Secret manque.
# Ne voit que la forme du README, --set : ni un fichier de valeurs (-f), ni --set-json.
require_provider_values() {
  local secret="$1" provider_option="$2" readme_section="$3" variables="$4"
  shift 4
  local variable given_variables="" missing_variables=""
  for variable in $variables; do
    if [ -n "${!variable:-}" ]; then
      given_variables="$given_variables $variable"
    else
      missing_variables="$missing_variables $variable"
    fi
  done

  if secret_exists "$secret"; then
    if [ -n "$given_variables" ]; then
      echo "Pas lu :$given_variables. Le cluster a déjà ces valeurs. Pour en changer : « $readme_section » dans $readme_file."
    fi
    return
  fi

  local provider_requested=no
  case "$*" in
    *"$provider_option"*) provider_requested=yes ;;
  esac
  if [ -n "$missing_variables" ] && { [ -n "$given_variables" ] || [ "$provider_requested" = yes ]; }; then
    refuse_start "« $readme_section » : il manque dans l'environnement :$missing_variables.
Donner toutes les valeurs, ou aucune pour garder le simulateur : voir cette section dans $readme_file."
  fi
}

# Construit l'image de chaque service de --build et la charge dans le cluster.
# Elle y passe par un fichier au nom fixe : par son nom, minikube garderait sur le
# poste une copie de chaque construction (~/.minikube/cache/images). `image load`
# rend 0 même quand il échoue (minikube v1.39.0,
# pkg/minikube/machine/cache_images.go#DoLoadImages) : on relit donc les images du
# cluster.
build_and_load_images() {
  local service image cluster_images
  if [ -z "$services_to_build" ]; then
    return
  fi
  archive_directory="$(mktemp -d)"
  trap 'rm -rf "$archive_directory"' EXIT
  local image_archive="$archive_directory/goodfood-image.tar"

  for service in $services_to_build; do
    image="$LOCAL_IMAGE_REPOSITORY/$service:$LOCAL_IMAGE_TAG"
    docker build -t "$image" "$(module_path_of "$service")"
    docker save -o "$image_archive" "$image"
    minikube image load -p "$GOODFOOD_MINIKUBE_PROFILE" "$image_archive"
    cluster_images="$(minikube image ls -p "$GOODFOOD_MINIKUBE_PROFILE")"
    if ! grep -qxF "$image" <<<"$cluster_images"; then
      echo "minikube n'a pas chargé $image dans le cluster. Les services installés n'ont pas changé." >&2
      exit 1
    fi
  done
  rm -rf "$archive_directory"
}

create_namespace_if_missing() {
  if [ -z "$(cluster_kubectl get namespace "$GOODFOOD_NAMESPACE" --ignore-not-found --output=name)" ]; then
    cluster_kubectl create namespace "$GOODFOOD_NAMESPACE"
  fi
}

# Retire ensuite le jeton de l'environnement : aucune commande qui suit n'en a besoin.
create_image_pull_secret_if_missing() {
  if ! secret_exists "$IMAGE_PULL_SECRET"; then
    GHCR_USER="$GHCR_USER" GHCR_TOKEN="$GHCR_TOKEN" jq -n '
      {".dockerconfigjson": ({auths: {"ghcr.io": {auth: ("\(env.GHCR_USER):\(env.GHCR_TOKEN)" | @base64)}}} | tojson)}' |
      create_secret "$IMAGE_PULL_SECRET" kubernetes.io/dockerconfigjson
  fi
  unset GHCR_USER GHCR_TOKEN
}

# Les trois Secrets que lit le chart de Keycloak, tirés au hasard : un jeu par
# cluster, gardé d'un lancement à l'autre. rtrimstr : sous Git Bash, openssl peut
# finir ses lignes par CRLF.
create_keycloak_secrets_if_missing() {
  secret_exists keycloak-admin ||
    openssl rand -hex 16 | jq -R '{username: "admin", password: rtrimstr("\r")}' | create_secret keycloak-admin
  # Court : il se tape à la main sur le téléphone du livreur.
  secret_exists keycloak-demo-users ||
    openssl rand -hex 6 | jq -R '{password: rtrimstr("\r")}' | create_secret keycloak-demo-users
  # Keycloak veut la clé en base64 sur une ligne, sans en-tête. Clé vide : aucun Secret, le script s'arrête.
  secret_exists keycloak-signing-key ||
    openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:2048 |
    jq -Rn '[inputs | rtrimstr("\r") | select(startswith("-----") | not)] | join("") | select(. != "") | {"private-key": .}' |
    create_secret keycloak-signing-key
}

# Sans ces valeurs, pas de Secret : Notification Service garde son simulateur.
# require_provider_values a vérifié qu'elles sont là toutes les quatre, ou aucune.
create_mailjet_secret_if_given() {
  if [ -n "${MAILJET_API_KEY:-}" ] && ! secret_exists "$MAILJET_SECRET"; then
    jq -n '{"api-key": env.MAILJET_API_KEY, "api-secret": env.MAILJET_API_SECRET,
            sender: env.MAILJET_SENDER, "demo-recipient": env.MAILJET_DEMO_RECIPIENT}' |
      create_secret "$MAILJET_SECRET"
    echo "Notification Service ne s'en sert qu'avec --set notification-service.email.provider=mailjet."
  fi
  unset MAILJET_API_KEY MAILJET_API_SECRET MAILJET_SENDER MAILJET_DEMO_RECIPIENT
}

# Sans ces valeurs, pas de Secret : Payment garde son Mock. require_provider_values a
# vérifié qu'elles sont là toutes les deux, ou aucune.
create_stripe_secret_if_given() {
  if [ -n "${STRIPE_API_KEY:-}" ] && ! secret_exists "$STRIPE_SECRET"; then
    jq -n '{"api-key": env.STRIPE_API_KEY, "webhook-secret": env.STRIPE_WEBHOOK_SECRET}' |
      create_secret "$STRIPE_SECRET"
    echo "Payment ne s'en sert qu'avec --set payment-service.payment.provider=stripe."
  fi
  unset STRIPE_API_KEY STRIPE_WEBHOOK_SECRET
}

# Pods qui ne sont ni prêts ni finis. Un Job raté laisse un pod par essai : seul le
# dernier compte.
unready_pods() {
  cluster_kubectl get pods --output=json | jq -r '
    [.items[]
      | select(.status.phase != "Succeeded")
      | select(any(.status.conditions[]?; .type == "Ready" and .status == "True") | not)]
    | group_by(.metadata.ownerReferences[0].name)[]
    | max_by(.metadata.creationTimestamp).metadata.name' | tr -d '\r'
}

print_failure_details() {
  local pod
  printf '\n%s\n' "Pods et Job du namespace $GOODFOOD_NAMESPACE :"
  cluster_kubectl get pods,jobs
  printf '\n%s\n' "Derniers événements d'alerte, les plus récents en bas (certains peuvent venir d'un essai précédent) :"
  cluster_kubectl get events --field-selector=type=Warning \
    --sort-by=.metadata.creationTimestamp --no-headers | tail -n 20
  for pod in $(unready_pods); do
    printf '\n%s\n' "Derniers journaux de $pod :"
    # 80 lignes : quand un droit est mal écrit, RabbitMQ en ajoute une cinquantaine
    # après celle qui nomme le compte.
    cluster_kubectl logs "$pod" --all-containers --tail=80
  done
}

# install_release <release> <chart> [options de Helm]
install_release() {
  local release="$1" chart="$2" helm_code=0
  shift 2
  local environment_values="$chart/values-${GOODFOOD_ENVIRONMENT:-}.yaml"
  if [ -f "$environment_values" ]; then
    set -- -f "$environment_values" "$@"
  fi
  # --reset-values : une commande sans --set reprendrait sinon ceux de la
  # précédente (Helm v4.3.3, pkg/action/upgrade.go).
  cluster_helm upgrade --install "$release" "$chart" \
    --wait --timeout 5m --reset-values "$@" || helm_code=$?
  if [ "$helm_code" -ne 0 ]; then
    # `|| true` : un diagnostic incomplet ne remplace pas le code de Helm.
    print_failure_details >&2 || true
    exit "$helm_code"
  fi
}

# Kubernetes donne ce compte à chaque pod qui n'en nomme pas : tous nos pods
# téléchargent ainsi leur image avec le jeton, Job compris, sans une ligne dans
# leur chart.
give_pull_secret_to_pods() {
  cluster_kubectl patch serviceaccount default \
    -p "{\"imagePullSecrets\":[{\"name\":\"$IMAGE_PULL_SECRET\"}]}" >/dev/null
}

# install_services [options de Helm]
# Les images passent devant les options reçues : pour Helm, le dernier --set
# l'emporte, donc celui de la personne.
install_services() {
  local service
  for service in $published_services; do
    set -- --set "$service.image.tag=$published_tag" "$@"
  done
  for service in $services_to_build; do
    set -- \
      --set "$service.image.repository=$LOCAL_IMAGE_REPOSITORY/$service" \
      --set "$service.image.tag=$LOCAL_IMAGE_TAG" \
      --set "$service.image.pullPolicy=Never" "$@"
  done
  install_release "$GOODFOOD_RELEASE" infra/helm "$@"
}

# Les services installés qui se servent de RabbitMQ : l'un de leurs conteneurs lit
# le Secret d'un compte, et ce compte porte leur nom (rabbitmq.accounts,
# infra/data/values.yaml). Un compte dont le service n'est pas là ne compte pas.
services_using_rabbitmq() {
  local accounts
  accounts="$(cluster_helm get values "$GOODFOOD_DATA_RELEASE" --all --output=json |
    jq -c '.rabbitmq.accounts' | tr -d '\r')"
  cluster_kubectl get deployments,statefulsets --output=json |
    jq -r --arg release "$GOODFOOD_RELEASE" --argjson accounts "$accounts" '
      [.items[]
        | select(.metadata.annotations["meta.helm.sh/release-name"] == $release)
        | .spec.template.spec.containers[].env[]?.valueFrom.secretKeyRef.name] as $secrets_read
      | [$accounts | to_entries[]
        | select(.key != "admin" and (.value.secret | IN($secrets_read[])))
        | .key]
      | join(" ")' | tr -d '\r'
}

# queues_without_reader <services>
# Leurs files sans lecteur ; pour un service qui n'en a encore créé aucune :
# « <service> (aucune file) ». Un service nomme les siennes <service>.<…>, et ne lit
# ni .retry ni .dlq (apis/asyncapi/README.md).
queues_without_reader() {
  local queues
  # RabbitMQ ne répond pas : aucune file connue, donc tous les services attendent.
  queues="$(cluster_kubectl exec "$RABBITMQ_POD" -- \
    rabbitmqctl --silent list_queues name consumers --formatter=json)" || queues="[]"
  jq -r --arg services "$1" '
    [.[] | select(.name | test("\\.(retry|dlq)$") | not)] as $queues_to_read
    | [$services | split(" ")[] as $service
      | [$queues_to_read[] | select(.name | startswith($service + "."))]
      | if length == 0 then "\($service) (aucune file)"
        else .[] | select(.consumers == 0).name end]
    | join(", ")' <<<"$queues" | tr -d '\r'
}

# print_missing_queue_readers <files sans lecteur>
print_missing_queue_readers() {
  printf '\n%s\n' "Toujours aucun lecteur après $QUEUE_READER_TIMEOUT_SECONDS secondes : $1"
  echo "Ce que RabbitMQ a refusé pendant cette attente, le plus récent en bas :"
  cluster_kubectl logs "$RABBITMQ_POD" --since="${QUEUE_READER_TIMEOUT_SECONDS}s" |
    grep -iE 'access_refused|precondition_failed|login refused|Failed to set permissions' |
    tail -n 10 || echo "rien. La cause est dans le journal du service, ou la file n'est plus dans son code."
  echo "Que faire : « Si le déploiement échoue » dans $readme_file."
}

# wait_for_replaced_pods <services>
# `helm --wait` n'attend pas la fin des anciens pods. Pendant la pause qui précède leur
# arrêt (shutdownDelaySeconds), ils lisent encore leur file : comptés comme lecteurs, ils
# cacheraient un nouveau pod que RabbitMQ refuse.
wait_for_replaced_pods() {
  local service_labels="app.kubernetes.io/name in (${1// /,})" deadline stopping_pods
  deadline=$((SECONDS + REPLACED_PODS_TIMEOUT_SECONDS))
  while [ "$SECONDS" -lt "$deadline" ]; do
    stopping_pods="$(cluster_kubectl get pods --selector="$service_labels" --output=json |
      jq '[.items[] | select(.metadata.deletionTimestamp)] | length' | tr -d '\r')"
    if [ "$stopping_pods" = 0 ]; then
      return
    fi
    sleep 1
  done
}

# Order et Payment se disent prêts dès que leur base répond : `helm --wait` ne voit
# pas que RabbitMQ les refuse. Un lecteur sur leur file, si.
# Deux limites, qui ne touchent aucun service aujourd'hui : celui qui ne ferait que
# publier n'a pas de file, et serait attendu pour rien ; celui qui a deux files passe
# dès que l'une est lue, même si RabbitMQ a refusé de créer l'autre.
wait_for_queue_readers() {
  local services unread_queues deadline
  services="$(services_using_rabbitmq)"
  if [ -z "$services" ]; then
    return
  fi

  printf '\n%s\n' "Attente d'un lecteur sur la file RabbitMQ de : $services"
  wait_for_replaced_pods "$services"
  deadline=$((SECONDS + QUEUE_READER_TIMEOUT_SECONDS))
  while true; do
    unread_queues="$(queues_without_reader "$services")"
    if [ -z "$unread_queues" ]; then
      return
    elif [ "$SECONDS" -ge "$deadline" ]; then
      print_missing_queue_readers "$unread_queues" >&2
      exit 1
    fi
    sleep 2
  done
}

# Les images sont lues dans le cluster : une option donnée à la main, ou un nom de
# chart qui ne suit pas son dossier, se voient ici.
print_installed_images() {
  local images image service tag origin
  local forgotten_services=""
  images="$(cluster_kubectl get deployments,statefulsets --output=json |
    jq -r --arg release "$GOODFOOD_RELEASE" '
      .items[]
      | select(.metadata.annotations["meta.helm.sh/release-name"] == $release)
      | .spec.template.spec.containers[].image' | tr -d '\r')"
  echo
  if [ -z "$images" ]; then
    echo "Installé dans le cluster $GOODFOOD_MINIKUBE_PROFILE : les bases et RabbitMQ, mais aucun service."
    return
  fi

  echo "Installé dans le cluster $GOODFOOD_MINIKUBE_PROFILE :"
  while IFS= read -r image; do
    tag="${image##*:}"
    service="${image%:*}"
    service="${service##*/}"
    case "$image" in
      "$LOCAL_IMAGE_REPOSITORY"/*) origin="construite sur ce poste" ;;
      *":$published_tag")
        origin="$published_origin"
        if contains_word "$modified_services" "$service"; then
          forgotten_services="$forgotten_services $service"
        fi
        ;;
      *) origin="choisie par le chart ou par une option" ;;
    esac
    # L'étiquette reste entière, pour pouvoir la recopier dans GOODFOOD_IMAGE_TAG :
    # sha-<commit> fait 44 caractères.
    printf '  %-22s %-44s %s\n' "$service" "$tag" "$origin"
  done <<<"$images"

  for service in $forgotten_services; do
    echo "Attention : ta branche modifie $service, mais c'est l'image de dev qui tourne."
    echo "Pour essayer ta version : ajouter --build $service."
  done
  if [ -n "$services_to_build" ]; then
    echo "Attention : la base d'un service construit ici garde les migrations de ta branche. Avant de"
    echo "revenir à l'image de dev, la vider : « Vider une base » dans infra/data/README.md."
  fi
}

# L'adresse publique ne s'ouvre qu'avec une commande qui reste lancée : le script la
# montre au lieu de la lancer. Elle nomme le profil, pour marcher quel que soit le
# cluster courant.
print_public_address_command() {
  local gateway_service public_url local_port
  gateway_service="$(cluster_kubectl get service "$GOODFOOD_GATEWAY_SERVICE" --ignore-not-found --output=name)"
  if [ -z "$gateway_service" ]; then
    return # pas de gateway dans cette branche : rien à ouvrir
  fi
  public_url="$(cluster_helm get values "$GOODFOOD_RELEASE" --all --output=json |
    jq -r '.global.publicUrl' | tr -d '\r')"
  # Le Service de la gateway porte le port de l'adresse publique, et le tunnel ouvre le même.
  local_port="${public_url##*:}"

  printf '\n%s\n\n' "Pour ouvrir GoodFood sur $public_url, lancer cette commande et garder le terminal ouvert :"
  # --bind-address force le passage par SSH, seul à ouvrir localhost sur tous les postes : sous
  # Linux, sans lui, minikube peut demander sudo et n'ouvrir que l'adresse du Service.
  echo "  minikube tunnel -p $GOODFOOD_MINIKUBE_PROFILE --bind-address localhost"
  printf '\n%s\n' "Le port $local_port de ce PC doit être libre avant de la lancer : s'il est pris, le libérer, puis la relancer. La suite : « Ouvrir GoodFood » dans $readme_file."
}

services_to_build=""
while [ "${1:-}" = "--build" ]; do
  if [ $# -lt 2 ]; then
    refuse_start "--build attend le nom d'un service."
  fi
  services_to_build="$services_to_build $2"
  shift 2
done
# Un service sans son --build : Helm le refuserait aussi, mais une fois les bases
# mises à jour.
case "${1:-}" in
  "" | -*) ;;
  *)
    refuse_start "« $1 » n'est pas une option de Helm. Un --build par service :
$(build_command "$services_to_build $*")"
    ;;
esac
for helm_option in "$@"; do
  case "$helm_option" in
    --build | --build=*)
      refuse_start "--build se donne avant les options de Helm, sous la forme --build <service>."
      ;;
  esac
done

published_services=""
unpublished_services=""
modified_services=""
published_tag=""
published_origin=""
dev_commit=""

require_tools "$readme_file" minikube helm jq git openssl
if [ -n "$services_to_build" ]; then
  require_tools "$readme_file" docker
fi
require_pinned_helm
require_cluster_answering
choose_images
require_published_images
require_environment_values
require_stripe_test_values
require_provider_values "$MAILJET_SECRET" notification-service.email.provider=mailjet "Envoyer de vrais e-mails" \
  "MAILJET_API_KEY MAILJET_API_SECRET MAILJET_SENDER MAILJET_DEMO_RECIPIENT" "$@"
require_provider_values "$STRIPE_SECRET" payment-service.payment.provider=stripe "Payer avec Stripe" \
  "STRIPE_API_KEY STRIPE_WEBHOOK_SECRET" "$@"
require_ghcr_credentials

build_and_load_images
create_namespace_if_missing
create_image_pull_secret_if_missing
create_keycloak_secrets_if_missing
create_mailjet_secret_if_given
create_stripe_secret_if_given
install_release "$GOODFOOD_DATA_RELEASE" infra/data
give_pull_secret_to_pods
install_services "$@"
wait_for_queue_readers
print_installed_images
print_public_address_command
