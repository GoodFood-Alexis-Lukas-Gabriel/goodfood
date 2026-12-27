# Avec quel outil envoyer la charge du pic de midi

Ce qui a été retenu est la décision D-52 du [livret](../livret-scrum.md) : k6, dans un conteneur posé à côté du cluster.
Comment s'en servir : [`tests/performance/`](../../tests/performance/README.md).

## Question

26/12/2026, pour GF-80. Quel outil joue le pic de midi sur GoodFood, et d'où le lancer ? Il doit :

- **se connecter comme le site**, avec Keycloak, puis renouveler un jeton qui ne vit que 5 minutes ;
- **garder le même débit** quand GoodFood ralentit, sinon le pic disparaît au moment où il devient intéressant ;
- **ouvrir souvent des connexions neuves** : sans elles, une nouvelle copie ne reçoit rien
  ([note](kubernetes-autoscaling.md#six-pièges)) ;
- **se mettre au rouge tout seul**, et laisser des courbes à montrer : Grafana n'était pas encore là (GF-79) ;
- **marcher sur les trois postes et dans la CD**, sans installation de plus.

## Réponse

### Les outils

| Outil | Ce qu'il apporte ici | Ce qui gêne |
|---|---|---|
| **k6** 2.4.0 | Un débit imposé, un script qui sait se connecter, des seuils qui rendent un code d'erreur, des courbes en direct et un rapport HTML | Un script en JavaScript ; licence AGPL-3.0, sans effet sur notre code tant qu'on ne modifie ni ne distribue k6 (`DÉDUIT`) |
| **Locust** 2.48.0 | Du Python, comme Payment et Delivery ; une page web pour changer la charge en direct | Il règle surtout un nombre de visiteurs : ils attendent quand GoodFood ralentit, et la charge baisse |
| Le script Python et `curl` de GF-68 | Déjà écrit et essayé, environ 990 requêtes par seconde | Ni courbe ni rapport ; Python sur chaque PC, et le tunnel ouvert |
| Gatling 3.17.0, JMeter 5.6.3 | Des rapports HTML | Java et un projet à part, pour le même résultat |
| Vegeta 12.13.0, oha 1.17.0, hey 0.1.5 | Très simples | Ne renouvellent pas un jeton (`DÉDUIT`) |

### D'où envoyer la charge

| Façon | Résultat |
|---|---|
| **Un conteneur sur le réseau Docker du cluster** | Retenu. Il joint le nœud sans tunnel, et ne prend rien au processeur du cluster. Essayé sous Linux |
| k6 installé sur le PC | Une installation par poste, et toute la charge passe par le tunnel |
| `--network host` | Avec Docker Desktop, une option à activer après s'être connecté à un compte Docker |
| Un pod du cluster | k6 prendrait son processeur au cluster qu'on mesure |

### Comment le conteneur joint GoodFood

- Le réseau Docker du cluster porte le nom du profil de minikube. Le Service de la gateway a aussi un port sur le nœud
  (`nodePort`), même sans tunnel.
- L'adresse publique, `http://localhost:8080`, est écrite dans les jetons, les pages de connexion et les cookies de Keycloak.
  Le réglage `hosts` de k6 la garde partout, et envoie quand même les requêtes au nœud.
- Rien n'est monté : le script entre par l'entrée standard, et les fichiers sortent avec `docker cp`. Un dossier monté
  poserait un problème de droits sous Linux et de chemins sous Git Bash.

### Ce qu'il faut savoir de k6

- **`ramping-arrival-rate`** impose un débit par paliers : les visites partent à l'heure, même si les précédentes ne sont pas
  finies. Quand tous les visiteurs prêts sont occupés, une visite ne part pas ; elle est comptée dans `dropped_iterations`.
- **`noVUConnectionReuse`** ferme les connexions à la fin de chaque visite. Avec dix lectures par visite, k6 ouvre dix fois
  moins de connexions qu'avec une par requête, et les nouvelles copies reçoivent quand même leur part.
- **`setup()` ne passe qu'une fois** : un jeton obtenu là expire pendant l'essai. Chaque visiteur doit renouveler le sien.
- **Le résumé contient ce que rend `setup()`, jeton compris** : `handleSummary` ne doit pas écrire l'objet entier.
- **La page de courbes retient k6** : il attend qu'elle soit fermée pour finir. Et le rapport n'a de courbes que si l'essai
  dure plus de trois fois le temps entre deux points (10 s par défaut).
- **Une mesure par étiquette n'est gardée que si un seuil la demande** : pour seulement l'afficher, on lui donne un seuil
  toujours vrai.
- **`k6 inspect` ne lit pas les variables d'environnement** sans `--include-system-env-vars`, contrairement à `k6 run`.

### Essais (26/12/2026, clusters jetables de 4 CPU et 6 144 Mio, sous Linux)

| Essai | Résultat |
|---|---|
| Essai complet, 200 visiteurs prêts | 140 558 requêtes et 661 commandes, aucune en échec. 95 % des réponses en moins de 34 ms, la plus longue en 1,6 s. 239 visites ne sont pas parties : il fallait plus de visiteurs prêts |
| Début du pic, 500 visiteurs prêts, avec la page de courbes | 56 726 requêtes et 161 commandes, aucune en échec, aucune visite perdue |
| k6 lui-même | Un cinquième de processeur et 133 Mio, hors du cluster |
| **Le lanceur du dépôt**, essai complet, 500 visiteurs prêts | Au vert, en 6 minutes : 143 891 requêtes, aucune en échec, aucune visite perdue. 661 commandes créées pour 661 doubles clics. Copies et temps de réponse : [note](kubernetes-autoscaling.md#combien-de-copies) |

La petite charge, sur une machine de GitHub, le 27/12/2026
([run](https://github.com/GoodFood-Alexis-Lukas-Gabriel/goodfood/actions/runs/52089690086)) : au vert, 472 requêtes sans échec, 21
commandes pour 21 doubles clics. L'étape dure 30 secondes, téléchargement de k6 compris. 95 % des réponses en 56 ms pour la carte
et en 107 ms pour une commande ; la plus longue, 144 ms. Aucune copie en plus n'y est attendue : ce cluster n'a pas la place
(`infra/helm/values-cd.yaml`).

## Sources

Lues le 26/12/2026.

- k6 2.4 : [`ramping-arrival-rate`](https://grafana.com/docs/k6/v2.4.x/using-k6/scenarios/executors/ramping-arrival-rate/),
  [visites perdues](https://grafana.com/docs/k6/v2.4.x/using-k6/scenarios/concepts/dropped-iterations/),
  [`setup()`](https://grafana.com/docs/k6/v2.4.x/using-k6/test-lifecycle/),
  [seuils](https://grafana.com/docs/k6/v2.4.x/using-k6/thresholds/),
  [courbes](https://grafana.com/docs/k6/v2.4.x/results-output/web-dashboard/),
  [options](https://grafana.com/docs/k6/v2.4.x/using-k6/k6-options/reference/) (`hosts`, `noVUConnectionReuse`),
  [codes de sortie](https://github.com/grafana/k6/blob/v2.4.0/errext/exitcodes/codes.go),
  [`summary.go`](https://github.com/grafana/k6/blob/v2.4.0/internal/js/summary.go) (`setup_data` dans le résumé).
- Autres outils : [Locust](https://docs.locust.io/en/stable/installation.html),
  [Gatling](https://docs.gatling.io/reference/install/oss/), [JMeter](https://jmeter.apache.org/usermanual/get-started.html),
  [Vegeta](https://github.com/tsenart/vegeta), [oha](https://github.com/hatoo/oha), [hey](https://github.com/rakyll/hey).
- Réseau : [`kic.go`](https://github.com/kubernetes/minikube/blob/v1.39.0/pkg/drivers/kic/kic.go) (nom du réseau de minikube),
  [Service](https://kubernetes.io/docs/concepts/services-networking/service/) (`nodePort` d'un `LoadBalancer`),
  [`--network host`](https://docs.docker.com/engine/network/drivers/host/).
- `k6 inspect` : essayé avec l'image `grafana/k6:2.4.0`.

## Limites

- **Le conteneur n'est essayé que sous Linux**, et c'est voulu : la charge se mesure sur le système où l'on déploierait (choix du
  27/12/2026).
- Locust, Gatling, JMeter, Vegeta, oha et hey : seule leur documentation a été lue.

## Pourra resservir pour

GF-77 à GF-79 (supervision), GF-81 (résilience), GF-85 (répétition générale), GF-106 (la même charge, avec Redis) et GF-112
(le contrôle des paiements).
