# Kubernetes : ce que le cours apporte au POC

Piste, pas une décision (voir le README de ce dossier).

## Question

Date : 2026-12-13. Ce que le cours Kubernetes de Gabriel (TP1 à TP9, Argo, Vault, PDF) peut apporter au POC, relié à la grille et aux consignes.

Pourquoi, en citant les attendus :
- Grille : « l'architecture interne de l'environnement managé est schématisée et présente les composants / services clés techniques. L'explication du schéma permet de comprendre le fonctionnement de cet environnement ».
- Grille : « 2 plateformes CI/CD sont expérimentées. Leur démonstration met en avant les avantages et inconvénients de chacune d'elles ».
- Grille : « 2 solutions techniques [...] sont expérimentées » (même formule), et « l'architecture physique présente les principaux composants et leur interaction ».
- Consignes §2 : « schéma explicatif des composants clés de l'orchestrateur (ex. pour Kubernetes : control plane, etcd, controller Manager, worker nodes, kube-proxy, kubelet, etc.) » ; CI/CD « (ex. GitHub Actions vs GitLab CI, Jenkins vs ArgoCD…) » ; solutions techniques « Solutions locales Kubernetes (ex. Kind vs Minikube ou vs OpenShift Local) ».

## Réponse

### Déjà prévu dans `docs/`
- Minikube, Helm (umbrella + sous-charts), Metrics Server, HPA sur Catalog ou Order avec requests/limits, Prometheus/Grafana : `docs/architecture-technique.md` (tableau des composants), `docs/qualite-exploitation.md` (tâche « démontrer le scaling »).
- CI/CD : GitHub Actions seul (`docs/ci-cd.md`), avec un job `deploy-minikube` (`helm upgrade --install`). Le même fichier dit que la seconde solution reste à choisir.
- `infra/minikube`, `infra/helm`, `infra/monitoring` : squelettes vides.

### Ce que le cours ajoute (pistes)
1. **Schéma de l'orchestrateur** (critère « architecture interne »). Le PDF (diapo « Control Plane vs Worker Nodes ») donne les éléments à placer : control plane = API Server (point d'entrée), etcd (état du cluster), Scheduler (choix du nœud), Controller Manager (boucles qui maintiennent l'état désiré) ; worker = kubelet, kube-proxy, container runtime ; objets Pod, Namespace, Service. La fiche ajoute la chaîne Deployment, ReplicaSet, Pod (TP2, TP7). Piste : un schéma à deux zones, avec en plus les composants du POC posés sur le worker (Ingress, Services, pods des 5 services). Fait le 2026-12-22 pour GF-96 : [schéma et explication](../schemas/kubernetes-components.md), avec ses sources dans la documentation de Kubernetes 1.37, la version de notre cluster.
2. **ArgoCD comme seconde CI/CD** (critère « 2 plateformes CI/CD »). Le PDF oppose push (Jenkins ou un pipeline qui écrit dans le cluster) et pull GitOps (un agent dans le cluster lit Git). TP_Argo : installation dans le namespace `argocd`, accès UI par port-forward, objet `Application` avec `prune` et `selfHeal` (étapes 1 à 3). Piste : GitHub Actions (CI + images) face à ArgoCD (CD pull vers Minikube) ; démo possible : modifier une valeur dans Git, ou une dérive à la main, et voir la réconciliation. Limite de la comparaison : ArgoCD ne remplace pas la partie CI (build, tests), donc la comparaison est celle de deux modèles de livraison, pas de deux outils équivalents. Le TP déploie un exemple public (`guestbook`), pas le chart du POC ; la fiche liste « GitOps / ArgoCD » comme non intégré.
3. **Probes et rolling update** (TP7). `readinessProbe` retire le pod des endpoints sans le redémarrer ; `maxSurge` et `maxUnavailable` règlent la mise à jour sans coupure. Piste : mettre ces réglages dans les charts des services et montrer `kubectl rollout status` / `undo` pendant la soutenance (le job `rollout échoué` de `demo-failure.yml` s'y rattache, à vérifier). La fiche note que liveness et startup probes ne sont pas vues.
4. **Helm** (TP8 et `TP_FINAL_BOSS/final-boss`, chart avec deployment, service, pvc, configmap, secret). Cycle `template`, `install`, `upgrade`, `rollback`. Piste : `helm template` comme contrôle en CI avant le déploiement ; le chart « final boss » montre un chart multi-composants piloté par `values.yaml`, proche de l'umbrella prévu.
5. **ConfigMap/Secret, Ingress, ressources** (TP4, TP6, PDF). ConfigMap pour la config non sensible, Secret pour le reste (le PDF rappelle qu'un Secret n'est qu'en base64 dans etcd). Ingress : nécessite un contrôleur ; sur Minikube, `minikube addons enable ingress` puis `minikube tunnel` (PDF). Requests/limits : le PDF explique que le Scheduler s'appuie sur les requests, OOMKilled au-delà de la limite mémoire, bridage CPU au-delà de la limite CPU : utile pour préparer le HPA.
6. **Vault** (TP_VAULT1/2). Injection par sidecar dans `/vault/secrets/...`, rôle lié à un ServiceAccount, mode dev réservé au labo. Piste, pas un besoin : `docs/` prévoit des Secrets Kubernetes pour Stripe et Mailjet ; Vault serait un plus pour la sécurité, au prix d'un composant de plus. À ne pas lancer sans décision.
7. **Filtrage réseau entre pods.** Avec minikube 1.39.0, Kindnet, le plugin réseau du cluster, applique les NetworkPolicy : essai du 2026-12-22 pour GF-64 ([note](minikube-bootstrap.md#kindnet-et-les-networkpolicy)). La page *Network Policy* de la doc de minikube, lue le 2026-12-16 via Context7 et datée du 2022-01-31, dit le contraire et conseille `--cni calico` : ce n'est pas nécessaire ici. Sert à la stratégie de tests (isolation des services) et au job `deploy-minikube` de `cd.yml`.
8. **Dépannage** (TP9) : `ImagePullBackOff`, `CrashLoopBackOff`, Pending, erreurs de Secret ; la routine `describe`, `logs`, `get events` sert à préparer la démonstration de résilience.

### Minikube face à une autre solution locale
Le cours n'utilise que Minikube (driver docker, `--cpus 4 --memory 4096`, addons ingress, StorageClass `standard`). Il n'apporte rien sur Kind, k3s ou OpenShift Local : la moitié « autre solution » de la comparaison doit venir d'ailleurs. Ce qu'il donne pour le côté Minikube : addons, `minikube tunnel`, `minikube dashboard`, provisionnement dynamique local.

## Sources

Cours (chemins relatifs au dossier de cours) :
- `B1_Cours/Kubernetes/FICHE_K8S_CONDENSEE.md`, `B1_Cours/Kubernetes/README.md`
- `B1_Cours/Kubernetes/Kubernetes-Deep-Dive-Orchestration-pour-Architectures-Cloud-Native (4).pdf` (lu en texte : composants, requests/limits, Ingress, Helm, Vault, GitOps/ArgoCD)
- `B1_Cours/Kubernetes/TP7/README.md`, `TP7/nginx-deployment-probes.yaml`, `TP8/README.md`, `TP9/README.md`
- `B1_Cours/Kubernetes/TP_Argo/Etape_1.md`, `Etape_2.md`, `Etape_3.md`, `application.yaml`
- `B1_Cours/Kubernetes/TP_FINAL_BOSS/final-boss/values.yaml`
- `B1_Cours/Architecture Cloud Native/Architecture-des-developpements-Cloud-Native-v2 (4).txt` (parcouru par mots-clés seulement)

Dépôt : `docs/architecture-technique.md`, `docs/qualite-exploitation.md`, `docs/ci-cd.md`, `infra/helm/README.md`, `infra/minikube/README.md`, `infra/monitoring/README.md`, `.github/CLAUDE.md`, `.claude/rules/poc-rules.md`. Consignes et grille du bloc 3 (textes extraits).

## Limites

- README de TP1 à TP6, TP_VAULT1/2 et manifests non relus en détail : le contenu vient de la fiche condensée et du PDF.
- Le PDF ne parle ni de HPA ni de Metrics Server (mots-clés cherchés, aucun résultat) : le HPA du POC ne vient pas du cours.
- Le TP Argo cible un dépôt d'exemple externe ; ArgoCD n'a pas été testé sur le dépôt GoodFood.
- Cours = supports d'intervenants, versions des outils non vérifiées ; rien n'a été exécuté ici.
- Le fichier `cadrage-poc.md` et `consignes-et-decisions.md` n'ont pas été relus pour cette note.

## Pourra resservir pour

Schéma de l'orchestrateur (soutenance), choix de la seconde solution CI/CD, comparaison de solutions locales Kubernetes, charts Helm et probes des services, démonstration du HPA et de la résilience.
