# Prometheus et Grafana : voir ce que fait GoodFood

Prometheus lit les mesures de chaque service toutes les 15 secondes et surveille quatre alertes. Grafana les
montre dans un seul tableau de bord, « GoodFood ». Les deux s'installent à part, dans leur propre release
Helm : en panne ou absents, ils n'empêchent pas GoodFood de tourner.

## Installer

Une fois GoodFood [déployé](../minikube/README.md#déployer), depuis la racine du dépôt :

```bash
bash infra/monitoring/install-monitoring.sh
```

Le script installe les deux pods, attend que Prometheus lise chaque service installé, RabbitMQ et le nœud du
cluster, puis affiche les commandes pour ouvrir Grafana. Le relancer met la supervision à jour ; le mot de
passe reste.

- **Le premier lancement est long** : environ 640 Mo à télécharger. Si Helm s'arrête au bout de cinq minutes
  avec un pod encore en `ContainerCreating`, relancer : le cluster n'a pas arrêté son téléchargement.
- **Après avoir ajouté un service** à GoodFood, relancer aussi : c'est ce script qui dit si Prometheus le lit.

## Ouvrir Grafana

Rien n'ouvre Grafana hors du cluster : on y accède par un tunnel, qui n'écoute que sur ce PC. Coller une fois
dans le terminal
[les lignes qui donnent `cluster_kubectl`](../data/README.md#avant-de-lancer-les-commandes-suivantes). La
première commande affiche le mot de passe, la seconde ouvre le tunnel ; garder le terminal ouvert :

```bash
cluster_kubectl get secret grafana-admin -o jsonpath='{.data.password}' | base64 -d; echo
cluster_kubectl port-forward service/grafana 3000:3000
```

Puis aller sur `http://localhost:3000`, avec le compte `admin`. Le tableau « GoodFood » est la page d'accueil :
le voici [pendant le pic de midi](../../docs/captures/monitoring/grafana-lunch-peak.png), et
[avec une alerte rouge](../../docs/captures/monitoring/grafana-red-alert.png).

Si le port 3000 est pris sur ce PC, écrire par exemple `3001:3000` et ouvrir `http://localhost:3001`.

Quand une mise à jour remplace le pod de Grafana, le tunnel se coupe : le rouvrir.

## Quand une tuile est rouge

Les quatre tuiles du haut sont les quatre alertes. « OK » : la mesure existe, et l'alerte est éteinte. « Pas
mesuré » : le service qui donne cette mesure n'est pas là, donc on ne sait pas. Les quatre à la fois :
Prometheus lui-même ne répond pas.

| Tuile | Ce qui s'est passé | À faire |
|---|---|---|
| Messages mis de côté | Un service n'a pas pu traiter un message : illisible, ou refusé après tous ses essais. | Le panneau « Messages mis de côté, par file » donne la file, et le début de son nom, le service. Lire son journal, corriger la cause, renvoyer le message, puis seulement le retirer de la file : supprimé avant, il est perdu. Les commandes, écrites pour Notification, sont dans [« Lire un message mis de côté, puis le rejouer »](../../services/notification-service/README.md#lire-un-message-mis-de-côté-puis-le-rejouer). |
| Commandes à reprendre à la main | Dans les 15 dernières minutes, la Saga n'a pas su finir une commande déjà payée. | Chercher « intervention manuelle requise » dans son journal : la ligne donne la commande et la raison. Pour un cas plus ancien que son pod, chercher les lignes `MANUAL_INTERVENTION` dans sa table `order_sagas`. Rembourser à la main si la livraison n'aura pas lieu (décisions D-24, D-27 et D-28 du [livret](../../docs/livret-scrum.md)). |
| Paiements en échec | Au moins cinq paiements refusés ou restés sans réponse en 5 minutes. | Chercher les lignes `DECLINED` et `UNAVAILABLE` dans la table `payments` de Payment : `failure_reason` donne la raison. Beaucoup d'`UNAVAILABLE` : le prestataire de paiement ne répond pas. |
| Service perdu | Prometheus lisait un service, et n'y arrive plus depuis une minute. | Le panneau « Métriques lues » dit lequel. Voir [dessous](#si-un-service-nest-pas-lu). |

Trois tuiles s'éteignent seules, même si personne n'a rien fait : elles disent qu'un cas vient d'arriver, pas
qu'il est réglé.

- **« Commandes à reprendre à la main »** : 15 minutes après le dernier cas.
- **« Paiements en échec »** : 5 minutes après les derniers échecs.
- **« Service perdu »** : 30 minutes après, si Prometheus ne trouve plus aucun pod de ce service (retiré, ou sans
  son annotation). Il disparaît alors aussi de « Métriques lues ». Tant qu'un pod trouvé ne répond pas, la
  tuile reste rouge.

## Si un service n'est pas lu

Regarder d'abord son pod, avec `cluster_kubectl get pods`. S'il n'est pas prêt, le problème vient du service,
pas de la supervision : voir [« Si le déploiement échoue »](../minikube/README.md#si-le-déploiement-échoue).

S'il est prêt, `install-monitoring.sh` donne la raison. Prometheus la montre aussi, sur
`http://localhost:9090/targets`, avec le tunnel
`cluster_kubectl port-forward service/prometheus 9090:9090`.

| Affiché | Cause | À faire |
|---|---|---|
| « Prometheus ne lui trouve aucune adresse » | Le pod n'a pas l'annotation `prometheus.io/scrape: "true"`. | L'ajouter dans `templates/deployment.yaml` de son chart, avec le port et le chemin, comme dans [celui de Catalog](../helm/charts/catalog-service/templates/deployment.yaml). |
| « 404 Not Found » | Le chemin de l'annotation `prometheus.io/path` est faux. | Le corriger : `/metrics` pour .NET et Python, `/actuator/prometheus` pour Spring Boot. |
| « connection refused » | Le service n'écoute pas sur le port de l'annotation `prometheus.io/port`. | Le corriger. |
| « 403 Forbidden », pour `kubelet` | Prometheus n'a pas le droit de lire le nœud. | Relancer le script : le chart remet ce droit. |
| « context deadline exceeded » ou « pas encore de réponse » | Le service met trop longtemps à répondre. | Relancer. Si cela revient, lire son journal. |

## Modifier le tableau

Le tableau vit dans Git, dans [`goodfood-dashboard.json`](grafana/goodfood-dashboard.json) : Grafana n'enregistre
pas ce qu'on change à l'écran.

1. Essayer la requête dans Grafana, page *Explore*.
2. La recopier dans le fichier.
3. Contrôler, avec Docker et sans cluster : `bash infra/monitoring/check-files.sh`. La CI lance le même script.
4. Relancer `install-monitoring.sh`, et regarder le résultat.

Le tableau se rafraîchit toutes les 15 secondes (`refresh`). Ce délai doit aussi être dans `refresh_intervals` :
sinon, Grafana l'ignore sans le dire, et la page reste figée.

Une alerte s'ajoute dans [`alerts.yml`](prometheus/alerts.yml), avec ses cas d'essai dans
[`alerts-test.yml`](prometheus/alerts-test.yml) et sa tuile dans le tableau : le contrôle refuse une alerte sans
tuile.

## Enlever

```bash
source infra/minikube/cluster-settings.sh
helm uninstall "$GOODFOOD_MONITORING_RELEASE" --kube-context "$GOODFOOD_MINIKUBE_PROFILE" --namespace "$GOODFOOD_NAMESPACE"
```

GoodFood ne bouge pas. Les mesures sont perdues ; le mot de passe de Grafana reste, pour une réinstallation.

## Limites

- **Aucune alerte ne sort de l'écran** : ni e-mail, ni message.
- **L'historique part avec le pod de Prometheus** : une nouvelle version, ou une alerte modifiée, en crée un
  autre, vide. Prendre ses captures avant.
- **Ce qu'un pod compte juste avant de s'arrêter est perdu** : Prometheus lit chaque service toutes les
  15 secondes. À un essai, cinq refus envoyés pendant un redémarrage de Payment : l'ancien pod en a traité trois,
  jamais comptés, et la tuile est restée verte. Les paiements, eux, sont bien dans la base.
- **« Lu » ne veut pas dire « prêt »** : un service dont la base est coupée donne encore ses mesures. Son état se
  voit avec `cluster_kubectl get pods`.
- **Une copie que Kubernetes n'arrive pas à placer** (`Pending`) ne se voit pas sur le tableau.
- **Tant que Delivery n'est pas installé, chaque commande payée allume « Commandes à reprendre à la main »** :
  personne ne répond à la Saga, qui abandonne après trois demandes, au bout d'une minute et demie environ
  (décision D-28). La tuile devient donc rouge pendant le [pic de midi](../../tests/performance/README.md)
  lui-même, et le reste jusqu'à 15 minutes après le dernier cas (vue rouge, puis verte, le 28/12/2026).
- **Ne pas jouer le [pic de midi](../../tests/performance/README.md) deux heures avant une démonstration**, une
  fois Delivery installé : ses commandes n'ont pas de livreur, et deux heures plus tard la Saga les
  donne toutes à reprendre à la main. La tuile devient rouge (lu dans le code de la Saga, pas essayé).
- **Un service dont Prometheus ne trouve plus aucun pod n'est signalé que 30 minutes** : c'est le temps qu'il
  s'en souvient. Retirer un service exprès allume donc aussi « Service perdu », pour ces 30 minutes.
- Les scripts n'ont pas été essayés sous Windows ni sous macOS.
