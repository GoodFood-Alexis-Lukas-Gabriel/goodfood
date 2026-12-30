# shellcheck shell=bash
#
# Installer une release Helm dans le cluster de GoodFood et, quand elle échoue, montrer
# pourquoi.
#
# Fichier chargé avec `source`, jamais lancé. Le chargent : deploy-goodfood.sh, dans
# infra/minikube/, et install-monitoring.sh, dans infra/monitoring/. Charger avant lui
# infra/minikube/cluster-settings.sh et infra/startup-checks.sh.
#
# Lu dans l'environnement :
#   GOODFOOD_ENVIRONMENT   ajoute le fichier values-<valeur>.yaml des charts qui en
#                          ont un

# Chaque commande qui vise le cluster passe par cette fonction ou par cluster_kubectl
# (infra/startup-checks.sh), qui nomment le contexte et le namespace : le script ne
# dépend pas du contexte courant.
cluster_helm() {
  helm --kube-context "$GOODFOOD_MINIKUBE_PROFILE" --namespace "$GOODFOOD_NAMESPACE" "$@"
}

# require_pinned_helm <fichier de réglages, à nommer dans le refus>
require_pinned_helm() {
  local settings_file="$1"
  local expected_version="v$GOODFOOD_HELM_VERSION"
  local found_version
  if ! found_version="$(helm version --template '{{.Version}}')"; then
    refuse_start "helm ne donne pas sa version (helm version)."
  fi
  require_pinned_version helm "$found_version" "$expected_version" "$settings_file" \
    "https://github.com/helm/helm/releases/tag/$expected_version"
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
