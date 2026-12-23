# GoodFood : instructions pour Claude Code

Répondre en français et garder les identifiants techniques tels quels.

## Contexte

- Projet d'école CESI (formation en 2 ans, en 4 blocs). Le bloc 3, en cours, consiste à réaliser le POC de la plateforme GoodFood. Rendu et soutenance le 8 janvier 2027 : aller à l'essentiel.
- Équipe : Alexis, Lukas et Gabriel. Gabriel est le « développeur Spring Boot » de `docs/plan-realisation.md` (§1, avec l'infra et la CI) et s'occupe aussi de l'outillage IA. Qui prend le reste (§2) : les décisions D-01 (services), D-03 (web et mobile), D-06 (RabbitMQ) et D-07 (supervision) de `docs/livret-scrum.md`.
- Cas d'étude : une franchise de 150 restaurants (France, Belgique, Luxembourg) qui fait 80 % de son chiffre en ligne. Son appli de commande est ancienne et n'a pas de mobile ; elle est à refaire et doit tenir les pics de charge.
- Ce qui est noté : les consignes et la grille d'évaluation du bloc 3, dans `docs/consigne/`. La grille (`.xlsx`) fait foi sur les attendus et leur poids. Le cours (TP, exemples) donne des pistes, pas des exigences : une proposition qui s'appuie dessus le présente comme une piste du cours. Pour la lire sans tableur, dézipper le fichier et lire `xl/sharedStrings.xml` et `xl/worksheets/`.
- `docs/` fait foi sur les choix du POC, sauf `docs/recherches/`, qui ne garde que des pistes. Le travail du bloc 1 (dossier `GoodFood_BLOCK1/`, hors Git) n'est qu'un historique : ses choix ont été remplacés.

## Fichiers d'instructions

- Les règles sont dans `.claude/rules/` et se chargent au démarrage, comme ce fichier.
- Un module reçoit son propre `CLAUDE.md` quand il a du code : commandes de build et de test, conventions propres.
- La règle d'or de lisibilité du code vit dans le plugin `code` et se charge à chaque séance : @.claude/marketplace/plugins/code/shared/lisibilite.md

## Où trouver quoi

| Besoin | Où |
|---|---|
| Périmètre, exigences, décisions ouvertes | `docs/cadrage-poc.md`, `docs/consignes-et-decisions.md` |
| Architecture | `docs/architecture-technique.md` |
| Qui fait quoi, détail d'un module | `docs/plan-realisation.md` : §1 gateway, Keycloak, Notification, infra et CI ; §2.2 Catalog ; §2.3 Order ; §2.4 Saga ; §2.5 Payment ; §2.6 Delivery ; §2.7 web ; §2.8 mobile |
| Données, tests, sécurité, exploitation | `docs/qualite-exploitation.md` |
| CI/CD | `docs/ci-cd.md`, `.github/workflows/` |
| Nommer une branche, écrire un message de commit ou un titre de PR | `docs/git-conventions.md` |
| Jira, DoR, DoD, preuves, soutenance | `docs/pilotage-soutenance.md` |
| Attendus notés | `docs/consigne/` |
| Accès à Git, GitHub, Jira et aux outils IA | `docs/connexion-git-jira.md`, `docs/installation-ia.md` |

## Façon de travailler

- Piste : quand une série de valeurs se décide selon une grille (cotes, notes, priorités), redonner la grille dans chaque question, et écrire dans le livrable, pour chaque valeur décidée, le cas et la raison qui la justifient. À proposer, jamais à imposer.
