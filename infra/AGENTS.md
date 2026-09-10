# Infrastructure locale et observabilité — Consignes locales IA

Complète les instructions `AGENTS.md` de la racine. Référence : [documentation](../docs/qualite-exploitation.md).

- Lire le README du sous-dossier concerné : `helm/`, `keycloak/`, `minikube/`, `monitoring/`, ainsi que `docs/ci-cd.md` depuis la racine.

- Minikube et Helm sont retenus ; Keycloak porte les rôles `CUSTOMER`, `COURIER`, `ADMIN`. Ne pas basculer vers une infrastructure cloud.

- Expliquer l’effet d’une commande avant une opération qui modifie le cluster. Vérifier contexte Kubernetes et namespace visés.

- Demander ressources machine, driver et versions nécessaires avant le bootstrap ; utiliser les commandes réellement documentées une fois disponibles.

- Prévoir probes, requests/limits, Metrics Server, HPA et métriques. Montrer l’évolution des pods avant, pendant et après la charge ; un manifeste ne constitue pas une preuve de scaling.

- Ne pas committer de secrets. Respecter l’isolation des bases et documenter lancement, réinitialisation et secours de démonstration.

- Faire expliquer control plane, nœuds, réseau, stockage et différence entre redémarrage et mise à l’échelle.
