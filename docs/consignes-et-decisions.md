# Sources pédagogiques et décisions à clarifier

Synthèse réalisée le 10 septembre 2026. Elle sert de repère à l'équipe et à l'IA ;
elle ne constitue ni une dispense de consigne ni une nouvelle décision technique.

## Sources consultées

- `Consignes/Consignes Projet Développement des applications logicielles.pdf`,
  dans le dossier parent du dépôt : 4 pages, consignes écrites.
- `Consignes/grille dévaluation Projet collaboratif superviser dev apps logicielles.xlsx`,
  même emplacement : feuille `Grille à points`.
- Les six documents de cadrage, architecture, réalisation, qualité, CI/CD et
  pilotage présents dans `docs/`, ainsi que les README des modules.

Les originaux de `Consignes/` ne sont pas versionnés dans le dépôt `goodfood/`.
Un membre disposant seulement du clone doit demander les originaux si leur
contenu exact devient nécessaire.

L'utilisateur a depuis ajouté `Ancienne_Archi/` dans le dossier parent. Son
inventaire comprend des schémas C4/Option 3, le contexte GoodFood, des rapports,
des maquettes et une archive ZIP de présentation. L'inventaire ne constitue pas
une lecture exhaustive : seuls le README de l'archive et les fichiers `README.md`
et `02_decisions_de_coherence_et_ecarts.md` du dossier
`Ancienne_Archi/Réalisation/Architecture Option 3/` ont été lus pour cette mise à jour.

## Décisions confirmées avec l'utilisateur

Source : réponses de l'utilisateur dans la conversation du 10 septembre 2026.

| Sujet | Décision |
|---|---|
| Outils de l'équipe | Le développeur Spring Boot utilise Codex via VS Code ; les deux autres utilisent Claude Code. |
| Dépôt GitHub | `GoodFood-Alexis-Lukas-Gabriel/goodfood` ; remote local SSH conforme au lien fourni. Authentification distante à vérifier séparément. |
| Jira | Site `goodfoodalexisgabriellukas.atlassian.net`, projet `SCRUM`, board `1` selon le lien fourni. Préfixe des tickets : `SCRUM-`. |
| Codex | Conseil par défaut ; édition des fichiers sur demande explicite. |
| Claude Code | Édition directe pour une tâche de développement/correction demandée, avec explications et vérifications. Une demande de conseil seul reste sans modification. |
| Informations manquantes | Les deux assistants doivent demander les informations nécessaires avant le travail qui en dépend. |
| Priorité documentaire | Les choix actuels de `goodfood/docs/` priment sur `Ancienne_Archi/`, qui reste une référence historique. Cet arbitrage ne doit pas être redemandé. |

Les niveaux individuels ne sont pas renseignés : les demander au moment d'une
explication si cela est nécessaire, sans bloquer la mise en place du workflow.
Ne pas déduire de la présence de l'archive de nouvelles règles d'usage de l'IA.

### Exemples d'écarts historiques à ne pas réintroduire

Les mentions historiques ci-dessous proviennent du document
`02_decisions_de_coherence_et_ecarts.md` cité plus haut ; les choix actuels
proviennent de `cadrage-poc.md` et `architecture-technique.md`.

| Archive Option 3 | Référence pour le POC actuel |
|---|---|
| Delivery en Node.js/TypeScript | Stack à répartir entre Jakarta EE et ASP.NET Core ; ne pas la déduire de l'archive. |
| Adapter BNB/PSP | Stripe Sandbox/Test et Mock local. |
| Application mobile client ajoutée à la cible | Web client React et mobile livreur dans le périmètre minimal. |
| Trajectoire modulith puis extraction de microservices | POC actuel en microservices selon le cadrage. |
| Integration Hub, Preparation et autres domaines de la cible | Plusieurs de ces composants sont explicitement exclus du POC actuel. |

Les points communs, comme React ou MongoDB pour Delivery, peuvent éclairer les
justifications. Une archive ne comble pas automatiquement une décision actuelle
manquante. Ses anciennes consignes d'évaluation concernent un autre travail et
ne remplacent pas celles du dossier `Consignes/` actuel.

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
| Attribution et stack de Catalog, Order, Saga, Payment, Delivery ; runtime Jakarta | À répartir selon le cadrage ; demander avant de créer un squelette dépendant de la stack. |
| Deuxième solution CI/CD et paire de solutions techniques à comparer | À préciser avant de préparer les démonstrations comparatives. GitHub Actions seul est documenté comme solution retenue. |
| Calendrier réel | Le PDF prévoit 5 jours de travail et 1 jour d'oral ; le pilotage propose les sprints 0 à 4 sans dates. Demander le calendrier avant d'établir un planning. |
| Répartition web/mobile, RabbitMQ/contrats, monitoring et charge | À préciser avant d'attribuer les tâches. |
| Transport du suivi GPS et provider d'itinéraire | À décider avant une implémentation qui dépend de ce choix. |
| Place de Notification dans la preuve des trois stacks | Bonus métier, mais le cadrage demande son démarrage et la consommation d'un événement pour sécuriser la démonstration Spring Boot. Ne pas l'écarter silencieusement. |

Une réponse n'est à redemander que si elle manque encore ou si le contexte a changé.
Quand l'équipe tranche, mettre à jour le document métier concerné et consigner
la date, la décision, sa justification, son auteur et la source de validation.
