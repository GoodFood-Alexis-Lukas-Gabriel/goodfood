#!/usr/bin/env bash
# Installe la supervision de GoodFood dans le cluster Minikube : Prometheus et Grafana,
# dans leur propre release Helm. Attend ensuite que Prometheus lise chaque service
# installé, RabbitMQ et le nœud du cluster, puis affiche comment ouvrir Grafana. Les
# postes de l'équipe et la CD lancent ce même script.
#
#   bash infra/monitoring/install-monitoring.sh
#
# À lancer après infra/minikube/deploy-goodfood.sh : sans GoodFood, il n'y a rien à lire.
# Le relancer met la supervision à jour ; le mot de passe de Grafana reste.
#
# Un contrôle de départ qui refuse sort avec le code EXIT_PRECHECK_REFUSED, défini dans
# infra/startup-checks.sh ; une installation qui échoue, avec le code de Helm ; un
# service que Prometheus n'arrive pas à lire, avec le code 1.
set -euo pipefail

# Les chemins partent de la racine du dépôt, ceux de detect-modules.sh compris.
cd "$(dirname "$0")/../.."
settings_file=infra/minikube/cluster-settings.sh
readme_file=infra/monitoring/README.md
# shellcheck source=../minikube/cluster-settings.sh
source "$settings_file"
# shellcheck source=../startup-checks.sh
source infra/startup-checks.sh
# shellcheck source=../helm-release.sh
source infra/helm-release.sh

# De quoi lire quatre fois chaque service (scrape_interval, prometheus/prometheus.yml).
SCRAPE_TIMEOUT_SECONDS=60

# Remplit installed_services : les services du dépôt qui tournent dans le cluster. Les
# applis web n'y sont pas, ni Keycloak, qui n'est pas un module : ils ne publient pas de
# métriques. Le pod porte le nom du module dans la même étiquette que lit Prometheus.
# Le `tr` de chaque lecture de jq : sous Git Bash, un jq.exe natif finit ses lignes par
# CRLF.
find_installed_services() {
  local detected_modules
  if ! detected_modules="$(bash .github/scripts/detect-modules.sh)"; then
    refuse_start "Les modules du dépôt ne se lisent pas (.github/scripts/detect-modules.sh)."
  fi
  installed_services="$(cluster_kubectl get deployments --output=json |
    jq -r --arg release "$GOODFOOD_RELEASE" --argjson modules "$detected_modules" '
      [$modules[] | select(.path | startswith("apps/") | not) | .name] as $services
      | [.items[]
        | select(.metadata.annotations["meta.helm.sh/release-name"] == $release)
        | .spec.template.metadata.labels["app.kubernetes.io/name"]
        | select(IN($services[]))]
      | join(" ")' | tr -d '\r')"
  if [ -z "$installed_services" ]; then
    refuse_start "Aucun service de GoodFood dans le cluster $GOODFOOD_MINIKUBE_PROFILE. L'installer d'abord : bash infra/minikube/deploy-goodfood.sh"
  fi
}

# Par 127.0.0.1 : Prometheus n'écoute qu'en IPv4, et localhost peut donner une adresse IPv6.
read_prometheus_targets() {
  cluster_kubectl exec deployment/prometheus -- \
    wget -qO- "http://127.0.0.1:9090/api/v1/targets?state=active"
}

# unread_sources <sources attendues> <cibles de Prometheus>
# Les sources sans aucune copie lue.
unread_sources() {
  jq -r --arg sources "$1" '
    [.data.activeTargets[]? | select(.health == "up") | .labels.app] as $read
    | ($sources | split(" ")) - $read
    | join(" ")' <<<"$2" | tr -d '\r'
}

# print_unread_sources <sources pas lues> <cibles de Prometheus>
print_unread_sources() {
  printf '\n%s\n' "Prometheus et Grafana tournent, mais Prometheus ne lit toujours pas, après $SCRAPE_TIMEOUT_SECONDS secondes :"
  jq -r --arg sources "$1" '
    [.data.activeTargets[]?] as $targets
    | ($sources | split(" "))[] as $source
    | [$targets[] | select(.labels.app == $source) | .lastError] as $errors
    | if $errors == [] then "  \($source) : Prometheus ne lui trouve aucune adresse"
      else "  \($source) : \($errors | map(select(. != "")) | first // "pas encore de réponse")" end
    ' <<<"$2" | tr -d '\r'
  echo "Que faire : « Si un service n'est pas lu » dans $readme_file."
}

# `helm --wait` dit seulement que Prometheus répond. Un service sans annotation, un port
# changé ou un droit refusé ne se voient que dans la liste de ce qu'il lit.
wait_for_scraped_targets() {
  local sources="$1" targets unread deadline
  printf '\n%s\n' "Attente de la première lecture par Prometheus de : $sources"
  deadline=$((SECONDS + SCRAPE_TIMEOUT_SECONDS))
  while true; do
    # Prometheus ne répond pas : aucune cible connue, donc toutes les sources attendent.
    targets="$(read_prometheus_targets)" || targets="{}"
    unread="$(unread_sources "$sources" "$targets")"
    if [ -z "$unread" ]; then
      return
    elif [ "$SECONDS" -ge "$deadline" ]; then
      print_unread_sources "$unread" "$targets" >&2
      exit 1
    fi
    sleep 2
  done
}

# Le tunnel reste ouvert tant que sa commande tourne : le script la montre au lieu de la
# lancer.
print_grafana_access() {
  local kubectl_command="minikube kubectl -p $GOODFOOD_MINIKUBE_PROFILE -- --context $GOODFOOD_MINIKUBE_PROFILE --namespace $GOODFOOD_NAMESPACE"
  printf '\n%s\n\n' "Pour ouvrir Grafana, lancer ces deux commandes et garder le terminal ouvert. La première affiche le mot de passe du compte admin, la seconde ouvre le tunnel :"
  echo "  $kubectl_command get secret grafana-admin -o jsonpath='{.data.password}' | base64 -d; echo"
  echo "  $kubectl_command port-forward service/grafana 3000:3000"
  printf '\n%s\n' "Puis aller sur http://localhost:3000. La suite : « Ouvrir Grafana » dans $readme_file."
}

if [ $# -gt 0 ]; then
  refuse_start "« $* » : ce script ne prend aucune option."
fi

installed_services=""

require_tools infra/minikube/README.md minikube helm jq
require_pinned_helm "$settings_file"
require_cluster_answering
find_installed_services

install_release "$GOODFOOD_MONITORING_RELEASE" infra/monitoring
# Les noms que prometheus.yml donne à ces deux sources.
wait_for_scraped_targets "$installed_services rabbitmq kubelet"
print_grafana_access
