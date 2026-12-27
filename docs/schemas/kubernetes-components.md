# L'intérieur de Kubernetes

![Notre cluster Minikube, un seul nœud. En haut, le control plane : etcd, Controller Manager, Scheduler. Au milieu, l'API Server. En bas, le worker : metrics-server, kubelet, kube-proxy, puis les pods et le Service d'Order. Six étapes numérotées suivent une mise à jour ; des flèches rouges montrent un pod qui tombe et que Kubernetes remplace. À droite, ce qui changerait avec plusieurs nœuds.](kubernetes-components.png)

Source du dessin : [schemas.html](schemas.html#kubernetes-components). État du dépôt au 22/12/2026.

**Le message :** on écrit l'état voulu, et Kubernetes y ramène la réalité tout seul.

## À dire à l'oral (environ deux minutes)

Montrer d'abord le grand cadre, puis suivre les numéros bleus, puis le rouge de bas en haut, puis le panneau de droite.

> Le grand cadre, c'est notre cluster : Minikube, une seule machine, donc un seul nœud. Il tient les deux rôles de Kubernetes. En haut, le control plane décide. En bas, le worker exécute. Au milieu, l'API Server : tous les ordres passent par lui, et il vérifie l'identité et les droits de chaque demande.
>
> Suivons une mise à jour d'Order, le service qui reçoit les commandes.
>
> 1. Le DevOps lance `helm upgrade`. Il ne donne pas une liste d'ordres : il écrit ce qu'il veut, « Order en version 2 ».
> 2. L'API Server range cet état voulu dans **etcd**, la mémoire du cluster. Voulu : version 2. Réel : version 1. Il y a un écart.
> 3. Le **Controller Manager** voit l'écart et crée un nouveau pod.
> 4. Le **Scheduler** choisit le nœud de ce pod. Ici, il n'y en a qu'un.
> 5. Le **kubelet**, l'agent du nœud, lance le conteneur et teste sa santé.
> 6. Le pod est prêt. **kube-proxy** dirige le trafic vers lui, et l'ancien pod s'arrête. L'adresse du Service, elle, n'a pas changé.
>
> Maintenant le rouge, de bas en haut. Le pod tombe. L'information remonte : zéro pod au lieu d'un. Les étapes 3 à 6 se rejouent, et personne n'a rien tapé.
>
> La montée en charge suit la même boucle : metrics-server mesure, et le HPA demande plus de pods au pic.
>
> Notre limite, disons-la : si cette machine tombe, tout tombe. Avec plusieurs nœuds, à droite, le Scheduler a un vrai choix, les pods d'un nœud perdu sont remplacés sur un autre, et le control plane vit à part, en trois exemplaires.

## Chaque composant, en une phrase

| Composant | Son rôle |
|---|---|
| **API Server** | Reçoit tous les ordres, vérifie l'identité et les droits, puis lit et écrit dans etcd |
| **etcd** | Garde l'état du cluster : ce qu'on veut et ce qui existe |
| **Controller Manager** | Fait tourner les boucles qui comparent voulu et réel, dont celle du HPA |
| **Scheduler** | Choisit le nœud de chaque nouveau pod, d'après la place libre |
| **kubelet** | Agent présent sur chaque nœud : lance les conteneurs, teste leur santé, les relance |
| **kube-proxy** | Écrit sur le nœud les règles réseau qui mènent d'un Service à ses pods prêts |
| **metrics-server** | Relève le CPU et la mémoire des pods auprès du kubelet, pour le HPA |
| **Pod** et **Service** | Le pod porte le conteneur et peut disparaître ; le Service est l'adresse fixe devant les pods |
| **HPA** | Change le nombre de pods selon la charge |

## Questions probables du jury

**« Un conteneur plante : tout le chemin rouge se rejoue ? »**
Non. Si seul le conteneur plante, le kubelet le relance sur place, dans le même pod. Le chemin rouge sert quand le pod entier disparaît : un nouveau pod le remplace.

**« Et si le control plane tombe ? »**
Les pods déjà lancés continuent de servir. Mais rien ne se répare et rien ne se déploie avant son retour. Chez nous, il est sur la même machine que les pods : ils tombent ensemble.

**« Pourquoi un seul nœud ? »**
Le POC tourne en local, sans cloud. Minikube sait créer plusieurs nœuds, mais sur le même PC : on verrait le Scheduler choisir, pas la résistance à la panne d'une machine.

**« Pourquoi trois exemplaires du control plane ? »**
etcd n'écrit que si une majorité de ses membres est d'accord. À trois, on peut en perdre un.

**« La mise à jour coupe-t-elle le service ? »**
Non : l'ancien pod s'arrête seulement quand le nouveau est prêt. Si le nouveau ne devient jamais prêt, l'ancien continue de servir, `helm upgrade --wait` finit en erreur, et on revient en arrière avec `helm rollback`.

**« Comment marche la montée en charge ? »**
metrics-server mesure, et le HPA compare à la cible toutes les 15 secondes, puis change le nombre de pods. Chez nous, tous les pods se partagent une seule machine : on montre le mécanisme, pas une puissance sans limite.

**« Où sont les données si le pod d'Order disparaît ? »**
Pas dans ce pod. Elles sont dans la base du service, sur un volume qui vit plus longtemps que les pods (base prévue par GF-72).

**« Le trafic passe-t-il par kube-proxy ? »**
Non. kube-proxy écrit des règles réseau sur le nœud, et ce sont elles qui envoient chaque requête vers un pod prêt.

**« Qui protège l'API Server ? »**
Trois contrôles à la suite : qui es-tu, en as-tu le droit, la demande est-elle acceptable. De plus, nos pods Catalog et Order ne reçoivent aucun jeton pour lui parler (`automountServiceAccountToken: false`).

**« Un nœud tombe : au bout de combien de temps ses pods sont-ils remplacés ? »**
Avec les réglages par défaut, au bout de cinq minutes environ : Kubernetes attend, au cas où le nœud reviendrait.

## Pour montrer ces deux cas en direct

- **Le pod qui tombe :** `kubectl delete pod <nom>`, avec `kubectl get pods --watch` dans un autre terminal. L'ordre arrive alors directement à l'API Server, sans venir du kubelet ; la suite est la même.
- **La mise à jour :** donner une étiquette d'image nouvelle, celle du commit, que la CD publie. Avec la même étiquette `dev`, le Deployment ne change pas et aucun pod n'est remplacé (`DÉDUIT` du chart d'Order et de la documentation des Deployments).
- **Un pod de plus passera :** Helm lance d'abord un Job de migration de la base. S'il échoue, la mise à jour s'arrête et l'ancienne version reste.
- **La montée en charge :** `bash tests/performance/run-lunch-peak.sh`, avec `kubectl get hpa -n <namespace> --watch` dans un autre terminal ([mode d'emploi](../../tests/performance/README.md)). Un pod de plus n'arrive pas tout de suite : metrics-server mesure toutes les 15 secondes, le HPA compare au même rythme, puis le pod doit démarrer. Au pic, le 3e Catalog est prêt après une quarantaine de secondes (mesuré le 26/12/2026).

## Ce qui est « prévu », et ce qui lève la marque

Tous les composants de Kubernetes dessinés en trait plein ont déjà tourné sur notre cluster. Ce qui manque est à nous :

| Élément | Ce qui manque au 22/12/2026 | La marque tombe quand |
|---|---|---|
| `helm upgrade` d'Order, ses pods et son Service | Plus rien : la CD de `dev` installe Order, ses pods et son Service avec le chart commun et leurs Secrets, créés par `infra/data` et par le script (GF-65), [run 51942047819](https://github.com/GoodFood-Alexis-Lukas-Gabriel/goodfood/actions/runs/51942047819) du 26/12. La marque reste sur le dessin jusqu'à sa prochaine mise à jour | Order tourne sur le cluster, dans la CD ou en recette |
| Un pod qui tombe et revient | À montrer (GF-81) | la démonstration a été jouée une fois |
| HPA | Écrit le 26/12/2026 pour Catalog et la gateway (GF-68). Il manque l'essai de charge (GF-80) | le nombre de pods a changé sous la charge |
| Client par la gateway | Il manque l'image et le chart de la gateway (GF-29) | une commande est passée par la gateway |

Pour retirer une marque sur le dessin : [README.md](README.md#mettre-à-jour-un-schéma).

## Preuves dans le dépôt

| Élément du schéma | Preuve |
|---|---|
| API Server, etcd, Controller Manager, Scheduler, kube-proxy et metrics-server tournent sur notre cluster | [Run de la CD du 22/12](https://github.com/GoodFood-Alexis-Lukas-Gabriel/goodfood/actions/runs/51153079195) (branche de GF-64), étape « Cluster state » : tous à `1/1 Running`. Le kubelet n'y est pas : c'est un programme du nœud, pas un pod |
| Un seul nœud | Même run, étape « Start Minikube » : `kubectl top nodes` n'en montre qu'un. Réglages du cluster : [cluster-settings.sh](../../infra/minikube/cluster-settings.sh) |
| Minikube, en local, sans cloud | [Cadrage](../cadrage-poc.md#2-prérequis-obligatoires-du-poc) §2 ; D-11 : [livret](../livret-scrum.md#5-décisions-déquipe) §5 |
| `helm upgrade` | Job `deploy-minikube` de [cd.yml](../../.github/workflows/cd.yml) ; GF-65 : [cadrage](../cadrage-poc.md#713-ep-10--plateforme) §7.13 |
| Pods et Service d'Order, tests de santé, Job de migration | Chart `infra/helm/charts/order-service/` (PR #37) |
| Client par la gateway | [Architecture](../architecture-technique.md#1-composants-techniques-nécessaires) §1 |
| metrics-server et HPA | « Démontrer le scaling » : [qualité et exploitation](../qualite-exploitation.md#tâche--démontrer-le-scaling) §3 |
| Pod qui tombe et revient | « Démontrer la résilience » : [qualité et exploitation](../qualite-exploitation.md#tâche--démontrer-la-résilience) §3 |

## Sources sur Kubernetes

Documentation de la version de notre cluster, 1.37 (dépôt `kubernetes/website`, branche `release-1.37`), lue le 22/12/2026 :

- rôle des composants, control plane et pods sur un même nœud dans un petit cluster : [architecture](https://kubernetes.io/docs/concepts/architecture/) ;
- l'API Server au centre : [échanges entre nœuds et control plane](https://kubernetes.io/docs/concepts/architecture/control-plane-node-communication/) ; ses trois contrôles : [accès à l'API](https://kubernetes.io/docs/concepts/security/controlling-access/) ; ce qui s'arrête sans lui : [dépannage du cluster](https://kubernetes.io/docs/tasks/debug/debug-cluster/) ;
- conteneur relancé, pod remplacé : [self-healing](https://kubernetes.io/docs/concepts/architecture/self-healing/) et [vie d'un pod](https://kubernetes.io/docs/concepts/workloads/pods/pod-lifecycle/) ;
- mise à jour : [Deployment](https://kubernetes.io/docs/concepts/workloads/controllers/deployment/) ; règles de kube-proxy : [adresses virtuelles](https://kubernetes.io/docs/reference/networking/virtual-ips/) ;
- montée en charge : [HPA](https://kubernetes.io/docs/concepts/workloads/autoscaling/horizontal-pod-autoscale/) et [chaîne des mesures](https://kubernetes.io/docs/tasks/debug/debug-cluster/resource-metrics-pipeline/) ;
- plusieurs nœuds : [trois control planes au moins](https://kubernetes.io/docs/setup/production-environment/tools/kubeadm/ha-topology/), [attente de cinq minutes](https://kubernetes.io/docs/concepts/scheduling-eviction/taint-and-toleration/), [volumes persistants](https://kubernetes.io/docs/concepts/storage/persistent-volumes/).

Autres documentations, lues le même jour : [majorité dans etcd](https://etcd.io/docs/v3.6/faq/), [Minikube à plusieurs nœuds](https://minikube.sigs.k8s.io/docs/tutorials/multi_node/), Helm ([hooks](https://helm.sh/docs/topics/charts_hooks/), [upgrade](https://helm.sh/docs/helm/helm_upgrade/)).
