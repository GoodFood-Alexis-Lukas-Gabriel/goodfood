# Sources pédagogiques et décisions à clarifier

Synthèse réalisée le 10 septembre 2026. Elle sert de repère à l'équipe et à l'IA ;
elle ne constitue ni une dispense de consigne ni une nouvelle décision technique.

## Sources consultées

- `docs/consigne/Consignes Projet Développement des applications logicielles.pdf` :
  4 pages, consignes écrites.
- `docs/consigne/grille dévaluation Projet collaboratif superviser dev apps logicielles.xlsx` :
  feuille `Grille à points`.
- Les six documents de cadrage, architecture, réalisation, qualité, CI/CD et
  pilotage présents dans `docs/`, ainsi que les README des modules.

Les originaux sont versionnés dans `docs/consigne/` depuis le 13/12/2026.
Avant, ils étaient dans un dossier `Consignes/`, hors du dépôt.

L'utilisateur a depuis ajouté le travail du bloc 1 : d'abord `Ancienne_Archi/`,
dans le dossier parent, aujourd'hui `GoodFood_BLOCK1/`, à la racine du clone et
hors Git. Son
inventaire comprend des schémas C4/Option 3, le contexte GoodFood, des rapports,
des maquettes et une archive ZIP de présentation. L'inventaire ne constitue pas
une lecture exhaustive : seuls le README de l'archive et les fichiers `README.md`
et `02_decisions_de_coherence_et_ecarts.md` du dossier
`GoodFood_BLOCK1/Réalisation/Architecture Option 3/` ont été lus pour cette mise à jour.

## Décisions confirmées avec l'utilisateur

Source : réponses de l'utilisateur dans la conversation du 10 septembre 2026, mises à jour les 12 et 13 décembre 2026 pour les outils et le préfixe Jira.

| Sujet | Décision |
|---|---|
| Outils de l'équipe | Les trois membres utilisent Claude Code. Le développeur Spring Boot (Gabriel) est passé de Codex à Claude Code le 12/12/2026 ; Codex n'est plus configuré dans le dépôt. |
| Dépôt GitHub | `GoodFood-Alexis-Lukas-Gabriel/goodfood` ; remote local SSH conforme au lien fourni. Authentification distante à vérifier séparément. |
| Jira | Site `goodfoodalexisgabriellukas.atlassian.net`, board `1` selon le lien fourni. Préfixe des tickets : `GF-` (décidé le 13/12/2026). Le projet a été créé avec la clé `SCRUM` : sa clé doit être `GF` dans Jira, sinon les clés `GF-…` des branches et des commits ne se relient à aucun ticket. |
| Hooks Git locaux | prek lance avant chaque commit la vérification de la clé `GF-` (scripts de `.githooks/`) et gitleaks (secrets), d'après `.pre-commit-config.yaml` à la racine. Un service ajoute son propre fichier, avec les outils de son langage, quand il a du code. Décidé le 13/12/2026. Quand un workflow ou `actions.lock` change, prek lance aussi `.githooks/check-actions-lockfile`, qui vérifie hors ligne que chaque action citée a une entrée dans le fichier de verrouillage (`gh actions-lock --verify-local`). C'est un confort : sans `gh` ou sans l'extension, il le dit et laisse passer ; la barrière reste la vérification de la PR (`--verify`). Limites acceptées : contournable (`--no-verify`), sans effet dans un clone où prek n'est pas activé. Décidé le 20/12/2026. |
| Rapport de Trivy | Le job `dependencies` de `security.yml` affiche le rapport complet de Trivy (toutes sévérités) dans le résumé du job ; seules CRITICAL et HIGH le font échouer. Pas d'envoi au code scanning (SARIF) : au moment de la décision, le dépôt était privé, et il demandait l'offre Team et GitHub Code Security ([recherche](recherches/ci-scanner-actions.md)). Décidé le 20/12/2026. |
| Seconde solution CI/CD | Jenkins, à comparer à GitHub Actions. Ce qu'il fait, pourquoi lui, et ce qui a été écarté : [livret](livret-scrum.md), D-08. Décidé le 22/12/2026 (GF-69). |
| Partage des tickets restants | Qui prend la Saga, le web, le mobile, RabbitMQ et ses contrats, la supervision et le test de charge : [livret](livret-scrum.md), D-01, D-03, D-06 et D-07. Raison : le rendu est le 8 janvier 2027, et ces tickets n'avaient personne. Décidé le 23/12/2026 par Gabriel (GF-25). |
| Statuts Jira | Les automatisations Jira font avancer un ticket d'après sa branche et sa PR (`pilotage-soutenance.md` §3), jamais jusqu'à `Terminé`, qui reste manuel après les preuves de la DoD. Pas de *smart commits*. Décidé le 13/12/2026. |
| Réglages Claude Code partagés | `.claude/settings.json` interdit à Claude de lire les fichiers de secrets (`.env` et ses variantes, clés `.pem` et `.key`). Limite connue : certaines commandes Bash, comme `grep -r`, peuvent encore les lire. Décidé le 13/12/2026. Un modèle de configuration sans secret s'appelle `env.example`, sans point au début : un `.env.example` serait ignoré par Git et illisible pour Claude. Décidé le 14/12/2026. Il déclare aussi le catalogue de plugins du dépôt, `goodfood` (`.claude/marketplace/`), pour toute l'équipe (détail dans `docs/installation-ia.md` §4). Décidé le 18/12/2026. |
| Guide IA | `docs/workflow-ia.md` dit où sont les instructions et donne quelques demandes utiles, dont une pour se faire expliquer le code écrit par Claude ; Claude ne joue pas le rôle de tuteur. Décidé le 13/12/2026. |
| Lisibilité du code | Une règle d'or : le code se lit sans son auteur (variables nommées, lisibilité avant une optimisation non mesurée, fonction qui en enveloppe une autre seulement quand l'appelant et l'appelé ne parlent pas du même métier). Elle vit dans le plugin `code` ; le `CLAUDE.md` de la racine l'importe, pour qu'elle se charge à chaque séance, chez chaque membre. Ce qui la vérifie : le linter de chaque langage dans la CI (à mettre en place avec les modules), la relecture d'un membre qui n'a pas écrit le code (section « Relecture » du modèle de PR) et l'agent `change-reviewer`. Faire taire un contrôle sur une ligne demande la raison écrite à côté (`.claude/rules/evidence-and-checks.md`). Remis à plus tard : un hook qui lance le linter après chaque modification de Claude, quand les linters de la CI existeront. Laissé de côté : mesurer le code écrit avec et sans la règle. Limites acceptées : le texte se charge aussi dans les séances sans code ; son chemin est écrit dans le `CLAUDE.md` ([livret](livret-scrum.md), DL-05). Décidé le 19/12/2026 (GF-86). Pistes et sources : [recherche](recherches/code-readability.md). |
| Conventions du code | Les conventions d'un module s'écrivent dans son `CLAUDE.md`, celles de plusieurs modules dans `.claude/rules/`. Le plugin `code` les fait lire avant de concevoir un changement, et propose une ligne à y ajouter quand un pattern retenu vaudra pour d'autres changements ; la ligne n'est écrite qu'avec l'accord du membre. Limite acceptée : un fichier de conventions peut dire faux si le code change sans lui. Décidé le 19/12/2026 (GF-86). |
| Comparaison de deux solutions techniques | RabbitMQ et Kafka, avec un même consommateur Spring Boot pour les deux. Ce qui est comparé, pourquoi cette paire, et ce qui a été écarté : [livret](livret-scrum.md), D-32. RabbitMQ reste le choix du POC. Décidé le 22/12/2026 (GF-95). |
| E-mails de Notification | Trois e-mails : « commande reçue » (GF-62), puis « commande annulée » et « commande livrée », avec une demande d'avis (GF-100). Tous partent à une seule adresse de démonstration, rangée dans un Secret. Les messages déjà traités sont gardés en mémoire, sans base. Pourquoi, et ce qui a été écarté : [livret](livret-scrum.md), D-45 à D-48. Limites acceptées : après un redémarrage, un message qui revient est traité deux fois (DL-45) ; les e-mails de tous les clients arrivent à la même adresse (DL-48). Décidé le 23/12/2026 (GF-61). |
| Dépôt public | Le dépôt est public depuis le 25/12/2026. Raison : le crédit gratuit de GitHub Actions de décembre était épuisé depuis le 24/12, plus aucune PR n'était contrôlée ; les contrôles d'un dépôt public sont gratuits ([recherche](recherches/github-actions-credit.md)). Seuls les trois membres peuvent écrire, toute autre personne ne peut que lire ([réglages](ci-cd.md#5-accès-au-dépôt-public)). Écartés : un moyen de paiement plafonné, attendre janvier, l'offre Team par un enseignant. Limites acceptées : n'importe qui peut copier le dépôt ; tout l'historique est lisible, avec les adresses e-mail des commits, `docs/consigne/` et les journaux de la CI. Remplace la décision du 20/12 de le garder privé. Décidé le 25/12/2026 (GF-26). |
| Protection de `dev` et `main` | Les rulesets de `.github/rulesets/` (`dev`, `main`, tags `v*`) sont appliqués par GitHub depuis que le dépôt est public ([ci-cd](ci-cd.md#3-protection-de-dev-et-main)). Vers `main`, l'approbation d'un autre membre est obligatoire, admins compris. Vers `dev`, ni approbation ni commits signés : les relectures sont suspendues, et la signature demanderait un réglage sur chaque poste. Les contrôles verts restent exigés pour les deux. Écartés : les deux obligations gardées sur `dev`, et une approbation que les admins pourraient contourner. Limite acceptée : un membre peut fusionner seul sa PR dans `dev`. Décidé le 20/12/2026, règle de `dev` allégée le 25/12/2026 (GF-26). |
| Relectures entre membres | Suspendues jusqu'à nouvel ordre : Alexis et Lukas ne relisent pas les PR. Une PR est relue par son auteur à la fusion, ou pas du tout, et les cases de la relecture et de la revue le disent : `[x]` « relue par son auteur à la fusion » ou `[ ]` « aucune relecture » ([marques de la DoD](pilotage-soutenance.md#tâche--définir-la-definition-of-done)). Tant que dure la suspension, la DoD (« une Pull Request a été revue ») et la revue croisée du [plan de réalisation](plan-realisation.md) ne sont tenues que par la relecture de l'auteur, ou pas du tout. Exception depuis le 25/12/2026 : une PR vers `main` demande l'approbation d'un autre membre. Décidé le 19/12/2026 (GF-22). |
| Actions de la CI | Chaque action des workflows, et celles qu'elle appelle, est figée sur un commit par le fichier de verrouillage de GitHub (`.github/workflows/actions.lock`, produit par l'extension `gh actions-lock`, tenu à jour par Dependabot). Ensuite, deux réglages du dépôt : exiger l'épinglage par SHA, que le fichier satisfait, et n'autoriser que les actions de GitHub et les 10 autres qu'on utilise. Raison : un tag comme `@v4` suit ce que l'auteur de l'action y met ; en mars 2026, ceux de `trivy-action`, que notre CI utilise, ont été déplacés vers un code qui volait les secrets ([note](recherches/github-actions-supply-chain.md)). Écartés : le SHA écrit à la main dans chaque `uses:`, et ne rien figer. Limite acceptée : une action absente du fichier, par exemple une ligne `uses:` changée sans le mettre à jour, empêche le workflow de partir (essayé le 20/12/2026 sur notre dépôt privé, offre Free). Décidé le 20/12/2026, à mettre en place dans GF-66. La vérification en ligne des PR utilise un jeton personnel limité aux dépôts publics, sans aucune permission (secret `ACTIONS_LOCK_TOKEN`) : au premier run de la PR de GF-66, GitHub a refusé au jeton du job la lecture de `trivy-action`, parce que l'organisation `aquasecurity` filtre les adresses IP. Écartés : la vérification hors ligne dans la CI, la vérification en ligne sauf Trivy, et Trivy lancé sans `trivy-action`. Limite acceptée : un secret de plus, lié au compte de Gabriel, à renouveler avant son expiration. Décidé le 20/12/2026. |
| Délai de Dependabot | Dependabot attend qu'une nouvelle version ait 14 jours avant de la proposer, au lieu de 3 par défaut : réglage `cooldown` de chacune des 5 entrées de `.github/dependabot.yml`, actif une fois le fichier sur `dev`, la branche par défaut. Raison : laisser le temps de repérer et de retirer une version piégée avant qu'une PR de Dependabot la fasse tourner dans notre CI ; 14 jours est la durée que la doc de Renovate donne en exemple pour ce but ([note](recherches/github-actions-supply-chain.md)). Les mises à jour de sécurité, liées à une alerte, partent sans attendre. Écartés : garder 3 jours, 7 jours, et couper les mises à jour de version jusqu'à la soutenance. Limites acceptées : les autres mises à jour arrivent deux semaines plus tard, y compris une correction de faille qui n'a pas encore d'avis publié ; la valeur est écrite dans chaque entrée ([livret](livret-scrum.md), DL-09). Vu le 25/12/2026 : Dependabot saute ce délai pour les images de `ghcr.io` et de `mcr.microsoft.com`, dont il ne sait pas lire la date ([note](recherches/ci-scanner-actions.md#suite-du-25122026--tri-de-17-pr-dependabot)) ; regarder leur date avant de fusionner. Décidé le 20/12/2026 (GF-66). |
| Montées de .NET et de Java | Dependabot ne propose plus de passer à une autre version majeure de .NET ni de Java : règles `ignore` de `.github/dependabot.yml`, pour leurs images et pour les paquets NuGet qui portent le numéro de .NET. Leurs correctifs (10.0.x, 21.x) arrivent toujours, et une mise à jour de sécurité liée à une alerte aussi. L'image `maven` est ignorée pour toutes ses versions, car son étiquette contient aussi celle de Java. Raison : la version est un choix de l'équipe (.NET 10, [livret](livret-scrum.md), D-12 et D-16 ; Java 21, DL-42), écrite à plusieurs endroits que Dependabot ne change pas ensemble. Le 25/12/2026, ses PR qui passaient l'image du SDK à .NET 11 avaient tous leurs contrôles verts, mais les fusionner aurait cassé la CD : l'image ne se construit plus ([note](recherches/ci-scanner-actions.md#suite-du-25122026--tri-de-17-pr-dependabot)). Rester ne coûte rien : .NET 10 et .NET 11 sont suivis tous les deux jusqu'au 14/11/2028. Écarté : fermer ces PR une à une, la règle ne se lirait alors nulle part dans le dépôt. Limite acceptée : personne ne sera prévenu d'une nouvelle version majeure. Décidé le 25/12/2026 (GF-66). |
| Faux positif de Gitleaks | Le constat du 20/12/2026 (règle `generic-api-key`, exemple `Idempotency-Key: <UUID>` du README d'Order, commit `8ff613c` des branches de GF-38 à GF-40) est ignoré par son empreinte dans `.gitleaksignore`, à la racine, avec sa raison en commentaire juste au-dessus. Raison : ce n'est pas un secret, le client choisit cette clé pour qu'une demande renvoyée retrouve la commande déjà créée (contrat d'Order) ; sans exception, le scan planifié du lundi, qui lit toutes les branches, et la PR de GF-38 échouent sur ce commit ([recherche](recherches/ci-scanner-actions.md)). Écartés : une exception pour toute ligne `Idempotency-Key` suivie d'un UUID (`.gitleaks.toml`), l'exemple changé par Alexis sans autre mesure, le scan planifié limité à `dev` et `main`, et ne rien faire. Limites acceptées : la fusion en squash de la branche d'Order dans `dev` créera un autre commit, donc une autre empreinte : tant que l'exemple reste tel quel, le contrôle `secrets` échouera après cette fusion, jusqu'à ce que la nouvelle empreinte soit ajoutée ; chaque nouveau faux positif demande sa ligne. Décidé le 20/12/2026 (GF-66). |
| Connexion et jetons | Keycloak, dans le cluster, avec un realm et des comptes de démonstration. Quand son pod est recréé, il ne garde que sa clé de signature, dans un Secret. Comment, pourquoi, et ce qui a été écarté : [livret](livret-scrum.md), D-41 et D-42. Limites acceptées : chacun se reconnecte alors une fois, et cette clé est à protéger, car qui l'a peut fabriquer un jeton pour n'importe quel rôle (DL-40). Décidé le 23/12/2026 par Gabriel (GF-30) : « 1 » pour la clé, la première de trois options, puis l'adresse unique avec le reste du plan (« on peut faire ta première option. Et on verra si on améliore après. »). |
| Cluster Minikube | Un seul script, dans [`infra/minikube/`](../infra/minikube/README.md), démarre le même cluster sur les postes et dans la CD. Les versions (minikube, Kubernetes, Helm), le driver, le réseau, les addons et les ressources par défaut ne sont écrits que dans son fichier de réglages ; seuls les CPU et la mémoire se changent par l'environnement, pour une machine plus petite comme le runner de la CD. Le script refuse de démarrer quand la mémoire libre ne couvre pas la demande et une marge : quand une machine Linux manque de mémoire, le noyau tue des programmes, Docker compris. Il refuse aussi un cluster existant qui a d'autres réglages, et n'efface jamais rien. La mémoire par défaut est choisie pour qu'un PC Windows de 16 Go démarre sans réglage ; la démo, avec tous les services et la supervision, en demandera plus par l'environnement. Raison : D-11 veut que tout le monde teste la même chose, et la CD essaie ainsi le script des postes à chaque push sur `dev` ou `main` ([recherche](recherches/minikube-bootstrap.md)). Écartés : un script pour les postes seuls, sans toucher à la CD ; la CD qui lit les réglages mais laisse l'action `setup-minikube` démarrer le cluster ; une cible `make` ; les deux valeurs du cours pour la mémoire par défaut, 8192 Mio (refusée sur un PC Windows de 16 Go) et 4096 (peu de place pour les services). Limites acceptées : la mémoire libre n'est mesurée que sous Linux ; la CD n'utilise plus le cache de l'action ; la mémoire par défaut sera peut-être trop juste avec la supervision (GF-78). Limite constatée à l'essai du 22/12/2026 : les CPU et la mémoire sont des plafonds posés par Docker, que Kubernetes ne connaît pas ; il croit avoir toute la machine. Décidé le 21/12/2026 par Gabriel, et le 22/12/2026 pour la mémoire par défaut (GF-64). |
| Déploiement dans Minikube | Un script installe les bases et RabbitMQ, puis tous les services de la branche, sur les postes comme dans la CD. À la fin, il attend que chaque service lise sa file RabbitMQ. Comment, pourquoi, et ce qui a été écarté : [livret](livret-scrum.md), D-35 à D-37. Limites acceptées : une PR plus longue, que les PR des charts de Catalog et d'Order (#33 à #37) attendent ; le contrôle des files ne se fait qu'à l'installation. Décidé par Gabriel (GF-65). Le 22/12/2026, le faire tout de suite (« Vas-y, GF-65 tout de suite, en deux PR. »), puis en une seule PR (« Mais je t'avais pas dit de plutôt faire GF65 et du coup de pas faire cette [PR] en attendant »). Le 23/12/2026, le plan, avec RabbitMQ dans la même PR plutôt que dans la suivante (« B »), puis le contrôle des files (« On a juste à avoir un check-up qui attend la mise en service de tout le monde avant d'accepter des requêtes. »). |
| Claude Code | Édition directe pour une tâche de développement/correction demandée, avec explications et vérifications. Une demande de conseil seul reste sans modification. |
| Informations manquantes | L'assistant doit demander les informations nécessaires avant le travail qui en dépend. |
| Priorité documentaire | Les choix actuels de `goodfood/docs/` priment sur `GoodFood_BLOCK1/` (le travail du bloc 1), qui reste une référence historique. Cet arbitrage ne doit pas être redemandé. |

Les niveaux individuels ne sont pas renseignés : les demander au moment d'une
explication si cela est nécessaire, sans bloquer la mise en place du workflow.
Ne pas déduire de la présence de l'archive de nouvelles règles d'usage de l'IA.

### Exemples d'écarts historiques à ne pas réintroduire

Les mentions historiques ci-dessous proviennent du document
`02_decisions_de_coherence_et_ecarts.md` cité plus haut ; les choix actuels
proviennent de `cadrage-poc.md` et `architecture-technique.md`.

| Archive Option 3 | Référence pour le POC actuel |
|---|---|
| Delivery en Node.js/TypeScript | Stack fixée par la décision D-01 du livret Scrum (18/12/2026) ; Python remplace Jakarta EE depuis le 13/12/2026 (décision D-09). Ne pas la déduire de l'archive. |
| Adapter BNB/PSP | Stripe Sandbox/Test et Mock local. |
| Application mobile client ajoutée à la cible | Web client React et mobile livreur dans le périmètre minimal. |
| Trajectoire modulith puis extraction de microservices | POC actuel en microservices selon le cadrage. |
| Integration Hub, Preparation et autres domaines de la cible | Plusieurs de ces composants sont explicitement exclus du POC actuel. |

Les points communs, comme React ou MongoDB pour Delivery, peuvent éclairer les
justifications. Une archive ne comble pas automatiquement une décision actuelle
manquante. Ses anciennes consignes d'évaluation concernent un autre travail et
ne remplacent pas celles de `docs/consigne/`.

## Exigences d'évaluation à préserver

| Exigence | Source | Conséquence pour l'accompagnement IA |
|---|---|---|
| Deux solutions CI/CD expérimentées et comparées en démonstration | PDF p. 1–2 ; grille B46/D46 : 3 points | Préparer des preuves et limites observées pour chacune ; une simple liste de produits ne suffit pas. |
| Deux solutions techniques expérimentées et comparées | PDF p. 2 ; grille B47/D47 : 3 points | Définir un objet et un scénario de comparaison ; la présence de trois stacks n'est pas une comparaison argumentée. |
| Architecture des composants et interactions | PDF p. 1–2 ; grille B45/D45 : 2 points | Faire expliquer les responsabilités et distinguer le schéma sans technologies demandé du schéma d'implémentation. |
| Cycle DevSecOps et métiers en interaction | PDF p. 1 ; grille B48:B49 | Relier développement, contrôles, livraison, exploitation et responsabilités humaines. |
| Architecture interne de l'orchestrateur | PDF p. 2 ; grille B50/D50 : 2 points | Savoir expliquer les composants Kubernetes, pas seulement lancer un chart. |
| Attributs qualité, place des tests et politique de sécurité du SI | PDF p. 1–2 ; grille B51:B53 | Justifier les tests et couvrir inventaire, risques/incidents, supervision et amélioration continue. Les scans seuls ne suffisent pas. |
| Organisation, bilan d'équipe et présentation | PDF p. 2–3 ; grille B54:B55 | Conserver décisions, difficultés réelles et améliorations ; ne pas inventer un retour d'expérience. |
| Maîtrise individuelle et réaction à un imprévu | Grille B69:D73, répété par candidat | Faire diagnostiquer, expliquer et justifier les choix ; préparer un exercice de panne. |
| Oral de 20 min puis 15 min d'échange ; au moins 10 min de démo conseillées | PDF p. 1, 3–4 | Répéter et chronométrer les scénarios avec un secours local. |

La grille distingue note collective (coefficient 1) et individuelle (coefficient 2),
cellules E11:F12. L'accompagnement doit donc développer une compréhension personnelle.

## État observé du dépôt

À la lecture initiale, les modules applicatifs ne contiennent que des README de
squelette. Les workflows GitHub Actions et leur documentation existent ; leur
présence ne prouve ni leur exécution ni la configuration du dépôt distant.
Cette observation datée doit être revérifiée lors des prochaines tâches.

## Questions ouvertes : ne pas trancher à la place de l'équipe

| Décision ou information | État et moment où demander une réponse |
|---|---|
| Niveau de chaque membre | Non précisé ; demander selon le besoin pédagogique de la séance. Les outils et profils d'intervention sont déjà confirmés ci-dessus. |
| Éventuelles nouvelles consignes de l'intervenant | Aucune règle d'usage IA supplémentaire explicitement confirmée ; demander sa source si une tâche en dépend. L'archive ne vaut pas validation du POC actuel. |
| Calendrier réel | Le PDF prévoit 5 jours de travail et 1 jour d'oral ; le pilotage propose les sprints 0 à 4 sans dates. Demander le calendrier avant d'établir un planning. |
| Transport du suivi GPS et provider d'itinéraire | À décider avant une implémentation qui dépend de ce choix. |
| Place de Notification dans la preuve des trois stacks | Bonus métier, mais le cadrage demande son démarrage et la consommation d'un événement pour sécuriser la démonstration Spring Boot. Ne pas l'écarter silencieusement. |

Une réponse n'est à redemander que si elle manque encore ou si le contexte a changé.
Quand l'équipe tranche, mettre à jour le document métier concerné et consigner
la date, la décision, sa justification, son auteur et la source de validation.
