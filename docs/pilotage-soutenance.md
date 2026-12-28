# GoodFood — Pilotage du projet et soutenance

## 1. Gestion du projet dans Jira

Site fourni par l'équipe : `https://goodfoodalexisgabriellukas.atlassian.net`.
Projet : clé `GF`, board : `1`. La présence du lien ne valide pas les réglages
du board, les rôles ou l'état du backlog. Voir [connexion Git/GitHub/Jira](connexion-git-jira.md).

### Tâche : créer et configurer le projet Jira

Sous-tâches :

1. créer le projet GoodFood ;
2. créer les types `Epic`, `Story`, `Task`, `Bug` et `Spike` ;
3. configurer le workflow ;
4. créer les versions ou jalons ;
5. créer les composants par service et par application ;
6. donner accès aux trois développeurs ;
7. définir les labels de stack : `spring`, `django`, `dotnet`, `react`,
   `mobile` et `infra`.

Livrable :

- board Jira utilisable et visible pendant la soutenance.

### Tâche : structurer le backlog Jira

Les Epics minimales sont :

| Epic | Contenu | Attribution |
|---|---|---|
| EP-00 Pilotage et Scrum | Organisation, sprints, risques et REX | À désigner |
| EP-01 Gateway et Auth | Spring Cloud Gateway et Keycloak | Développeur Spring Boot |
| EP-02 Catalog | Catalogue minimal | Alexis (D-01) |
| EP-03 Order | Commande et statuts | Alexis (D-01) |
| EP-04 Saga | Orchestration et compensations | Alexis (D-01) |
| EP-05 Payment | Stripe Sandbox et Mock | Lukas (D-01) |
| EP-06 Delivery | Mission, GPS, MongoDB et temps réel | Lukas (D-01) |
| EP-07 Web Client | Parcours de commande React | Alexis (D-03) |
| EP-08 Mobile Livreur | Mission, itinéraire et livraison | Au premier qui a fini ses tickets (D-03) |
| EP-09 Notification bonus | RabbitMQ et Mailjet | Développeur Spring Boot |
| EP-10 Plateforme | Minikube, Helm et GitHub Actions | Développeur Spring Boot |
| EP-11 Qualité et sécurité | Sonar, tests et scans | Responsabilité partagée |
| EP-12 Observabilité | Prometheus, Grafana, HPA et charge | Développeur Spring Boot (D-07) |
| EP-13 Démonstration | Scénarios, support et répétition | Responsabilité partagée |

Sous-tâches :

1. transformer chaque section technique de ce document en Story ou Task ;
2. ajouter des critères d'acceptation ;
3. relier les dépendances ;
4. estimer les éléments ;
5. prioriser les éléments indispensables avant les bonus ;
6. placer les bonus après validation du parcours obligatoire ; seule Notification ne l'attend pas, et passe après les autres tickets du développeur Spring Boot (D-46) ;
7. identifier clairement les tâches hors POC.

### Tâche : désigner les rôles Scrum

Rôles à répartir :

- Product Owner : tient les priorités, clarifie les besoins et accepte les
  stories ;
- Scrum Master : anime les cérémonies, suit les obstacles et maintient le
  livret Scrum ;
- référent technique : maintient la cohérence des contrats et décisions ;
- référent qualité/sécurité : suit Sonar et les scans.

Une personne peut tenir plusieurs rôles, mais les responsabilités doivent être
écrites et visibles.

## 2. Suivi Scrum

### Tâche : définir la Definition of Ready

Une Story est prête si :

- sa description est comprise ;
- ses critères d'acceptation sont écrits ;
- ses dépendances sont identifiées ;
- son contrat API ou événement est suffisamment défini ;
- elle est estimée ;
- un responsable peut la prendre sans nouvelle décision bloquante.

### Tâche : définir la Definition of Done

Une Story passe à `Terminé` si :

- le code est poussé ;
- une Pull Request a été revue ;
- les tests passent ;
- le Quality Gate passe ;
- aucun secret n'est détecté ;
- l'image Docker est construite ;
- les probes et métriques existent pour un service ;
- la documentation et les contrats sont mis à jour ;
- le composant est déployable dans Minikube ;
- les critères d'acceptation sont démontrés.

La DoD vaut pour la Story, qui peut demander plusieurs Pull Requests : une PR
n'a pas à faire passer sa Story à `Terminé` à elle seule. Dans la PR, chaque case des
critères d'acceptation, de la relecture et de la DoD porte une de ces quatre
marques :

- `[x]` : prouvé, avec le lien vers la preuve ;
- barré (`~~…~~`), avec la raison : sans objet pour cette Story, par exemple
  les probes pour une Story sans service ;
- `[ ]` suivi de « après fusion » ou de « dans GF-<n> », et de l'endroit où ce
  sera vérifié, par exemple « après fusion : vérifié à la première fusion de
  `dev` vers `main` » pour un workflow qui ne tourne que sur `main` ;
- `[ ]` suivi de « aucune relecture », pour les seules cases de la relecture
  et de la revue : la PR n'a été relue par personne, pas même par son auteur à
  la fusion. Cette marque ne sert que tant que les relectures entre membres
  sont suspendues ([décision du 19/12/2026](consignes-et-decisions.md#décisions-confirmées-avec-lutilisateur)) ;
  la case reste non prouvée.

La PR peut être fusionnée dans `dev` quand chaque case porte une marque. La
Story passe à `Terminé` dans Jira quand tout ce qui s'applique à elle est prouvé.

### Tâche : organiser les sprints

Découpage initial proposé :

| Sprint | Objectif |
|---|---|
| Sprint 0 | Répartition, contrats, monorepo, Minikube, CI et squelettes |
| Sprint 1 | Catalogue, commande, paiement Mock et premier flux RabbitMQ |
| Sprint 2 | Saga, livraison, MongoDB et application mobile |
| Sprint 3 | Stripe, GPS temps réel, sécurité, tests et observabilité |
| Sprint 4 | Stabilisation, charge, démonstration et documentation |

Pour chaque sprint :

1. définir un objectif mesurable ;
2. sélectionner les Stories prioritaires ;
3. vérifier la capacité des trois développeurs ;
4. suivre quotidiennement l'avancement ;
5. démontrer le résultat en Sprint Review ;
6. réaliser une Rétrospective ;
7. créer des actions d'amélioration ;
8. mettre à jour le livret Scrum.

### Tâche : tenir le Daily et le suivi des obstacles

Chaque Daily doit répondre à :

- ce qui a été terminé ;
- ce qui sera réalisé ;
- les blocages ;
- les dépendances entre développeurs ;
- les risques pour la démonstration.

Les blocages importants doivent être enregistrés dans Jira, avec :

- leur description ;
- leur impact ;
- leur responsable ;
- leur action de résolution ;
- leur date de résolution.

### Tâche : maintenir le livret Scrum

Le livret vivant est tenu dans [`livret-scrum.md`](livret-scrum.md) et mis à jour à
chaque cérémonie. Il doit contenir :

- composition et rôles de l'équipe ;
- objectifs des sprints ;
- captures du backlog ;
- décisions prises ;
- difficultés rencontrées ;
- actions correctives ;
- résultats de Sprint Review ;
- résultats de Rétrospective ;
- évolution du périmètre ;
- axes d'amélioration.

## 3. Traçabilité Git et Pull Requests

### Tâche : relier Jira et Git

Sous-tâches :

1. utiliser la clé Jira dans les branches et commits ;
2. lier chaque Pull Request à sa Story ;
3. utiliser des branches courtes, créées depuis `dev` ;
4. protéger `dev` et `main` ;
5. imposer au moins une revue ;
6. imposer la réussite des contrôles CI ;
7. fusionner en squash vers `dev`, et par commit de fusion de `dev` vers `main` ;
8. conserver un historique permettant de démontrer la participation de chacun.

Les PR des stories visent `dev`, la branche par défaut. Un autre membre que
l'auteur teste `dev` sur son poste (recette) ; `dev` passe dans `main` à la
Sprint Review, quand toutes ses stories sont validées : le Product Owner ouvre
la PR `dev` → `main` (décision D-10 du [livret Scrum](livret-scrum.md)).

Noms de branches, messages de commit et titres de PR, avec des exemples :
[git-conventions.md](git-conventions.md).

### Mise en œuvre

**Connexion Jira ↔ GitHub.** L'app *GitHub for Jira* est installée et l'organisation
`GoodFood-Alexis-Lukas-Gabriel` (repo `goodfood`) est connectée. Jira détecte alors
la clé `GF-…` dans les branches, commits et Pull Requests et l'affiche dans le
panneau *Development* de chaque issue.

**Automatisations Jira** (*Project settings → Automation*) :

| Déclencheur GitHub | Statut visé |
|---|---|
| Branch created | `En dev` |
| Pull request created | `En cours de revue` |
| Pull request merged | `A tester` |

Les trois règles visent les statuts du projet Jira, en français. *Branch created* agit
sur le ticket dont la clé est dans le nom de la branche. Jira relie aussi à une Pull
Request les clés citées dans sa description (« Dépend de », « Bloque ») : les deux
règles de Pull Request ont donc une condition, `{{pullRequest.sourceBranch}}` contient
`{{issue.key}}-`, et ne font bouger que le ticket de la branche (`GF-26` pour
`docs/GF-26-…`). Une branche qui ne porte pas la clé ne fait plus bouger son ticket.
L'offre Jira Free limite l'automatisation à 150 étapes par mois pour tout le site ;
une fois ce quota épuisé, les règles s'arrêtent jusqu'à sa remise à zéro
([recherche](recherches/jira-smart-commits.md)).

*Smart commits* désactivés : seules les automatisations ci-dessus changent un statut,
et `Terminé` reste manuel, après les preuves de la DoD.

**Garde-fous dans le dépôt** :

- Hooks locaux, lancés par prek — à activer une fois par clone (voir
  [.githooks/README.md](../.githooks/README.md)). `commit-msg` bloque un message
  sans clé Jira ; `prepare-commit-msg` préfixe automatiquement depuis le nom de branche ;
  gitleaks bloque un secret avant le commit.
- Job CI `jira-key` ([.github/workflows/pr-lint.yml](../.github/workflows/pr-lint.yml)) :
  échoue si ni la branche ni le titre de PR ne portent de clé, et bloque alors la
  fusion : les rulesets de `dev` et `main` l'exigent ([ci-cd.md](ci-cd.md) §3).
- Revue croisée : [.github/CODEOWNERS](../.github/CODEOWNERS) nomme les relecteurs
  (`@Kizz4`, `@sogluk76`, `@AlexisMettendorff`), et GitHub leur demande une
  relecture à chaque PR. L'approbation d'un autre membre n'est obligatoire que
  vers `main`.

## 4. Risques et arbitrages

### Tâche : maintenir le registre des risques

Risques initiaux à suivre :

| Risque | Action préventive |
|---|---|
| Trois stacks difficiles à intégrer | Contrats OpenAPI/AsyncAPI définis tôt |
| Minikube trop lourd | Limites de ressources et répétition sur la machine finale |
| Stripe indisponible | Provider Mock local |
| Mailjet indisponible | Bonus non bloquant et provider simulé |
| GPS ou carte indisponible | Itinéraire et positions simulés |
| Saga ou RabbitMQ instable | Scénario nominal minimal et tests d'idempotence |
| Application mobile non prête | Priorité haute et validation sur appareil tôt |
| Pipeline trop longue | La lancer au début de la soutenance |
| Démonstration réseau instable | Données et providers locaux de secours |

Chaque risque doit posséder :

- une probabilité ;
- un impact ;
- un responsable ;
- une mesure préventive ;
- un plan de secours.

## 5. Préparation de la soutenance

### Tâche : préparer les scénarios de démonstration

Scénario nominal :

1. lancer la pipeline ;
2. présenter rapidement architecture cible et architecture réelle ;
3. connecter le client ;
4. passer une commande ;
5. réussir le paiement ;
6. récupérer la livraison sur le mobile ;
7. montrer le GPS ;
8. livrer la commande ;
9. montrer la Saga terminée ;
10. montrer Minikube, [Grafana](../infra/monitoring/README.md) et la pipeline réussie ;
11. montrer Mailjet si le bonus est disponible.

Les étapes 3 et 4 se jouent aussi sans le site, dans un terminal :
[montrer la connexion et la gateway](login-and-gateway-demo.md).

Scénarios d'échec :

1. paiement refusé avec le Mock ;
2. pipeline bloquée par un test ou un Quality Gate ;
3. redémarrage d'un pod ;
4. éventuelle redelivery RabbitMQ sans doublon.

Les scénarios 3 et 4 se jouent avec les
[pannes provoquées](../tests/resilience/README.md), scènes `order-pod` et
`redelivery`, avant d'ouvrir le site.

Comparaison de deux solutions techniques, en trois minutes et hors du cluster :
RabbitMQ et Kafka reçoivent les mêmes messages de la Saga. Le déroulé, la mémoire
à prévoir et le plan de secours sont dans son
[README](../tests/comparisons/broker/README.md#la-démonstration-en-trois-minutes).

### Tâche : préparer les preuves

Sous-tâches :

1. captures Jira ;
2. historique Git et Pull Requests ;
3. résultats Sonar ;
4. résultats des scans ;
5. résultats de tests ;
6. dashboard Grafana ;
7. HPA avant/pendant/après la charge ;
8. architecture cible et réelle ;
9. liste des changements par rapport au PowerPoint ;
10. axes d'amélioration ;
11. vidéo ou captures de secours.

### Tâche : répéter la soutenance

Sous-tâches :

1. répartir la parole ;
2. chronométrer la présentation ;
3. réserver la majorité du temps à la démonstration ;
4. tester toutes les machines et connexions ;
5. répéter les scénarios d'échec ;
6. préparer un plan de secours ;
7. noter les questions techniques probables ;
8. corriger les points faibles après chaque répétition.
