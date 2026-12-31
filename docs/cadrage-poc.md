# GoodFood — Cadrage du POC

## 1. Objet

Ce document consolide le périmètre minimal du POC après analyse :

- du PowerPoint d'architecture initial ;
- des schémas C4 et de l'Option 3 ;
- des consignes écrites du Bloc 3 ;
- des conseils de l'intervenant ;
- des décisions prises par la nouvelle équipe de trois développeurs.

Le dossier documentaire distingue ensuite :

- les composants indispensables au POC et le bonus Mailjet ;
- l'architecture technique retenue ;
- le lot déjà attribué au développeur Spring Boot ;
- le travail réparti entre les deux autres développeurs ;
- les exigences de qualité et le pilotage du projet.

## 2. Prérequis obligatoires du POC

La démonstration doit impérativement contenir :

1. un backend en microservices utilisant trois technologies :
   - Spring Boot ;
   - Python (Django), qui remplace Jakarta EE depuis le 13/12/2026 ([livret Scrum](livret-scrum.md), décision D-09) ;
   - ASP.NET Core/C# ;
2. une orchestration locale avec Minikube ;
3. une application web permettant réellement de passer une commande ;
4. une application mobile livreur permettant :
   - de récupérer une commande ;
   - de consulter un itinéraire ;
   - de transmettre une position GPS ;
   - de confirmer la livraison ;
5. une stratégie Saga pour coordonner commande, paiement et livraison ;
6. un paiement utilisable avec Stripe Sandbox et un provider Mock local ;
7. un test de charge montrant la mise à l'échelle des pods ;
8. une pipeline CI/CD avec au moins un scénario de réussite et un scénario d'échec.

## 3. Périmètre minimal des microservices

### 3.1 Services indispensables

| Service | Fonctions minimales | Données principales | Stack | Attribution |
|---|---|---|---|---|
| Catalog Service | Lister restaurants, menus, produits, prix et disponibilités préchargés | PostgreSQL | ASP.NET Core | Alexis |
| Order Service | Gérer un panier minimal, créer une commande et exposer son statut | PostgreSQL | ASP.NET Core | Alexis |
| Saga Orchestrator | Coordonner paiement et livraison, conserver l'état de la Saga et déclencher les compensations | PostgreSQL | ASP.NET Core | Alexis |
| Payment Service | Exécuter un paiement avec Stripe Sandbox ou le Mock local, publier succès ou échec | PostgreSQL | Python (Django) | Lukas |
| Delivery Service | Créer et affecter une mission, recevoir le GPS, exposer le suivi et confirmer la livraison | MongoDB | Python (Django) | Lukas |

Les cinq services ci-dessus forment le cœur fonctionnel minimum. Catalog Service a en plus un cache Redis, dont il sait se
passer ([livret Scrum](livret-scrum.md), D-51).

La répartition entre les deux développeurs restants et leurs stacks, Python
(Django) et ASP.NET Core/C#, est la décision D-01 du
[livret Scrum](livret-scrum.md) (18/12/2026, et 23/12/2026 pour la Saga).

### 3.2 Service bonus

| Service | Fonctions minimales | Stack | Attribution |
|---|---|---|---|
| Notification Service | Consommer un événement de commande ou de livraison et envoyer un email via Mailjet | Spring Boot | Développeur Spring Boot |

Mailjet est un bonus fonctionnel, mais Notification Service permet également de démontrer qu'un microservice Spring Boot participe réellement aux échanges RabbitMQ.

Il doit rester très simple :

- un consumer RabbitMQ ;
- un template d'email ;
- un adapter Mailjet ;
- un provider local simulé pour les tests ;
- aucun SMS ni notification push dans le POC.

## 4. Éléments exclus du POC

Les éléments suivants restent pertinents pour l'architecture cible, mais ne seront pas développés dans le POC :

- Customer Service ;
- Restaurant Service ;
- Local Assortment Service ;
- Preparation Service ;
- Complaint Service ;
- Supplier Service ;
- Reservation Service ;
- Integration Hub ;
- service de comptabilité ;
- ELK ;
- aide à la décision ;
- migration du legacy ;
- fournisseur cloud ;
- haute disponibilité multi-cluster.

## 5. Points restant à décider en équipe

1. Répartition des cinq services obligatoires : décidée le 18/12/2026, et le 23/12/2026 pour la Saga (livret Scrum, D-01).
2. Choix du runtime Jakarta EE : sans objet depuis le passage à Python (Django) (livret Scrum, D-09).
3. Répartition de l'application web et de l'application mobile : décidée le 23/12/2026 (livret Scrum, D-03).
4. Technologie temps réel de Delivery Service : SSE, avec repli par polling, décidé le 23/12/2026 (livret Scrum, D-04).
5. Provider d'itinéraire simulé : un trajet fixe à Lille, décidé le 23/12/2026 (livret Scrum, D-05).
6. Responsable de RabbitMQ et des contrats AsyncAPI : décidé le 23/12/2026 (livret Scrum, D-06).
7. Responsable de Prometheus/Grafana et du test de charge : décidé le 23/12/2026 (livret Scrum, D-07).
8. Deuxième solution CI/CD demandée dans la consigne écrite : Jenkins, décidé le 22/12/2026 (livret Scrum, D-08).

## 6. Point de vigilance

Mailjet est un bonus métier, mais Notification Service ne doit pas être la seule preuve fragile de la présence de Spring Boot.

Pour sécuriser la démonstration des trois technologies :

- Spring Cloud Gateway doit être présenté comme une application Spring Boot exécutée dans Minikube ;
- Notification Service doit être démarré et consommer au moins un événement ;
- au moins un service Python (Django) et un service ASP.NET Core doivent participer au parcours principal.

La consigne écrite demande également deux solutions CI/CD. GitHub Actions est la solution principale de GoodFood ; la seconde est Jenkins (livret Scrum, D-08). Elles sont comparées, mesures à l'appui, dans [ci-cd.md](ci-cd.md#la-comparaison).

## 7. Backlog Jira détaillé

Décomposition des Epics (voir [pilotage](pilotage-soutenance.md#tâche--structurer-le-backlog-jira)) en Stories et Tasks
prêtes à saisir. Les breakdowns métier proviennent du [plan de réalisation](plan-realisation.md)
et de l'[intégration/qualité/exploitation](qualite-exploitation.md).

### 7.1 Conventions

- **Clés** : celles du projet Jira `GF`, reportées ici le 13/12/2026 à la place des clés indicatives d'origine, groupées par Epic (`GF-2xx` = EP-02…).
- **Types** : `Story` (valeur démontrable), `Task` (travail technique sans démo directe), `Spike` (décision à instruire, boîte de temps).
- **Estimation** : en **jours-homme** (j). Valeurs initiales à re-challenger en Sprint 0 (planning poker). Total POC ≈ **130 j** pour 3 développeurs sur 5 sprints.
- **Resp.** : `SB` = développeur Spring Boot (lot fixe) · `Équipe` = responsabilité partagée.
- **Labels** (jeu figé) : `spring`, `django`, `dotnet`, `react`, `mobile`, `infra`.
- **Definition of Ready / Definition of Done** : celles du [pilotage](pilotage-soutenance.md#tâche--définir-la-definition-of-done). Une Story de service ne passe à `Terminé` que si l'image Docker est construite, les probes + métriques existent et le composant se déploie dans Minikube.

### 7.2 Synthèse

| Epic | Titre | Resp. | Est. (j) | Sprints |
|---|---|---|---|---|
| EP-00 | Pilotage et Scrum | Équipe | 6,5 | 0 → 4 |
| EP-01 | Gateway et Auth | SB | 10 | 0 → 2 |
| EP-02 | Catalog | Alexis | 7 | 1 |
| EP-03 | Order | Alexis | 9,5 | 1 |
| EP-04 | Saga | Alexis | 9,5 | 2 |
| EP-05 | Payment | Lukas | 10 | 1 → 3 |
| EP-06 | Delivery | Lukas | 13,5 | 0 → 3 |
| EP-07 | Web Client | Alexis | 7,5 | 1 → 3 |
| EP-08 | Mobile Livreur | Gabriel | 8,5 | 0 → 3 |
| EP-09 | Notification bonus | SB | 4,5 | 3 |
| EP-10 | Plateforme | SB | 9 | 0 → 4 |
| EP-11 | Qualité et sécurité | Équipe | 12,5 | 0 → 4 |
| EP-12 | Observabilité | SB | 8,5 | 3 → 4 |
| EP-13 | Démonstration | Équipe | 5,5 | 4 |

Priorisation : tout l'indispensable du parcours (§2) avant les bonus. Exception : Notification (EP-09) n'attend pas GF-76, mais passe après les autres tickets du développeur Spring Boot (D-46). GF-100 est écrit côté Notification : l'e-mail de livraison part avec Delivery, celui d'annulation partira quand Order publiera son message.

### 7.3 EP-00 — Pilotage et Scrum

- **Objectif** : board Jira exploitable, cadre Scrum écrit, traçabilité et risques suivis pendant tout le POC.
- **Resp.** : Équipe (Scrum Master pilote).

| Clé | Type | Titre | Est. (j) | Dépend de | Sprint | Labels |
|---|---|---|---|---|---|---|
| GF-19 | Task | Créer et configurer le projet Jira | 1 | — | 0 | infra |
| GF-20 | Task | Structurer le backlog (ce document → Jira) | 1 | GF-19 | 0 | infra |
| GF-21 | Task | Désigner les rôles Scrum (PO, SM, référent technique, référent qualité/sécurité) | 0,5 | — | 0 | — |
| GF-22 | Task | Publier Definition of Ready + Definition of Done dans le repo | 0,5 | — | 0 | — |
| GF-23 | Task | Planifier les sprints 0 → 4 (objectifs mesurables, capacité) | 0,5 | GF-20 | 0 | — |
| GF-24 | Task | Ouvrir et tenir le registre des risques | 0,5 | — | 0 | — |
| GF-25 | Task | Créer et maintenir le livret Scrum | 1 | GF-21 | 0 → 4 | — |
| GF-26 | Task | Mettre en place la traçabilité Git ↔ Jira (clé dans branches/commits, PR liées, protection `main`, squash) | 0,5 | GF-19 | 0 | infra |
| GF-27 | Task | Mettre en place le suivi des obstacles dans Jira | 0,5 | GF-19 | 0 | — |

**Critères d'acceptation**

- GF-19 — types `Epic/Story/Task/Bug/Spike`, workflow aux statuts du [livret Scrum](livret-scrum.md#21-workflow-jira) (§2.1), composants par service et par application, labels de stack créés, les 3 développeurs ont accès.
- GF-20 — chaque Epic EP-00 → EP-13 possède ses Stories/Tasks, avec critères d'acceptation, dépendances et estimation ; tâches hors POC (§4) identifiées par un label `hors-poc`.
- GF-25 — livret versionné (`docs/livret-scrum.md`) : composition/rôles, objectifs de sprint, captures du backlog, décisions, difficultés, actions correctives, résultats de Review/Rétro, évolution du périmètre.
- GF-26 — rulesets de `dev`, de `main` et des tags `v*` : checks CI requis, squash merge vers `dev` et commit de fusion de `dev` vers `main`, ≥ 1 review vers `main` ; appliqués par GitHub depuis que le dépôt est public, le 25/12/2026 (cf. [ci-cd](ci-cd.md#3-protection-de-dev-et-main), livret Scrum D-10).

### 7.4 EP-01 — Gateway et Auth

- **Objectif** : point d'entrée unique sécurisé, Keycloak comme fournisseur d'identités, JWT validé à la gateway **et** dans chaque service.
- **Resp.** : SB · **Dépend de** : EP-10 (Minikube/Helm) pour le déploiement.

| Clé | Type | Titre | Est. (j) | Dépend de | Sprint | Labels |
|---|---|---|---|---|---|---|
| GF-28 | Story | Spring Cloud Gateway : routage 5 services, CORS, corrélation | 2 | GF-65 | 0 → 1 | spring, infra |
| GF-29 | Story | Validation des JWT à la gateway | 2 | GF-28, GF-30 | 1 | spring |
| GF-30 | Story | Realm Keycloak de démonstration (rôles + utilisateurs) | 2 | GF-64 | 1 | spring, infra |
| GF-31 | Story | Propagation du JWT aux microservices + règles d'accès client/livreur | 1,5 | GF-29 | 1 | spring |
| GF-32 | Task | Routage temps réel (WebSocket/SSE) pour Delivery Service via la gateway | 1,5 | GF-29, GF-53 | 2 | spring |
| GF-33 | Task | Documentation de lancement et de démonstration (gateway + auth) | 1 | GF-31 | 4 | — |

**Critères d'acceptation**

- GF-28 — routes `/catalog/**`, `/orders/**`, `/payments/**`, `/delivery/**`, `/saga/**` résolues vers les services ; en-tête `X-Correlation-Id` généré s'il est absent et propagé ; CORS ouvert pour l'origine de l'app web.
- GF-29 — JWKS Keycloak configuré ; token absent/expiré/invalide → `401` ; token valide → requête transmise ; endpoint `/actuator/health` de la gateway `UP` dans Minikube.
- GF-30 — realm `goodfood` importable (`infra/helm/charts/keycloak/realm-export.json`) ; rôles `CUSTOMER`, `COURIER`, `ADMIN` ; utilisateurs `demo-client`, `demo-livreur`, `demo-admin` ; clients OIDC pour web (public/PKCE) et mobile.
- GF-31 — les microservices reçoivent et re-valident le JWT ; missions de livraison réservées au rôle `COURIER`, dans la gateway et dans Delivery (`GET /delivery/deliveries/available` et `/delivery/deliveries/mine`, tout `POST` sous `/delivery/deliveries/`) ; consultation d'une commande réservée au `CUSTOMER` propriétaire ; `403` sinon.
- GF-32 — canal temps réel traverse la gateway avec authentification ; testé avec un client (navigateur ou script) ; fallback documenté.

### 7.5 EP-02 — Catalog

- **Objectif** : catalogue minimal préchargé permettant de composer une commande complète.
- **Resp.** : Alexis · **Stack** : `dotnet` · **Dépend de** : GF-72 (schéma/compte PostgreSQL), GF-28 (routage), GF-71 (OpenAPI).

| Clé | Type | Titre | Est. (j) | Dépend de | Sprint | Labels |
|---|---|---|---|---|---|---|
| GF-34 | Story | Modèle minimal du catalogue (`Restaurant`, `Product`, `MenuItem`) | 2 | GF-72 | 1 | dotnet |
| GF-35 | Story | API Catalogue (REST + OpenAPI) | 3 | GF-34, GF-28 | 1 | dotnet |
| GF-36 | Task | Tester et conteneuriser Catalog Service | 2 | GF-35, GF-66 | 1 | infra |

**Critères d'acceptation**

- GF-34 — au moins 1 restaurant et plusieurs produits ; prix et disponibilités portés par le modèle ; jeu de données de démonstration reproductible et **recréé automatiquement** sur environnement vierge (seed idempotent + migrations PostgreSQL) ; note documentée : Restaurant Service et Local Assortment Service hors POC.
- GF-35 — `GET /restaurants`, `GET /restaurants/{id}`, `GET /restaurants/{id}/menu`, endpoint de santé ; routes protégées par JWT ; erreurs HTTP homogènes (problem+json) ; contrat OpenAPI versionné sous `apis/openapi/` ; l'app React peut afficher un restaurant et son menu via la gateway.
- GF-36 — tests unitaires (règles de disponibilité) + tests d'intégration API/PostgreSQL + test de validation JWT, verts en CI ; Dockerfile ; probes `live`/`ready` ; métriques exposées ; service intégré au chart Helm et détecté par `ci.yml`.

### 7.6 EP-03 — Order

- **Objectif** : créer une commande à partir du panier React, en figer le contenu et exposer son statut pendant toute la démo.
- **Resp.** : Alexis · **Stack** : `dotnet` · **Dépend de** : GF-70 (contrats RabbitMQ), GF-72, GF-28.

| Clé | Type | Titre | Est. (j) | Dépend de | Sprint | Labels |
|---|---|---|---|---|---|---|
| GF-37 | Story | Modèle de commande minimale + statuts | 2 | GF-72 | 1 | dotnet |
| GF-38 | Story | API Commande (création, consultation, cloisonnement client) | 3 | GF-37, GF-28 | 1 | dotnet |
| GF-39 | Story | Intégration Order Service à RabbitMQ | 2,5 | GF-37, GF-70 | 1 | dotnet |
| GF-40 | Task | Tester et conteneuriser Order Service | 2 | GF-38, GF-39, GF-66 | 1 | infra |

**Critères d'acceptation**

- GF-37 — modèles `Order`, `OrderItem`, `OrderStatus` ; statuts `PENDING_PAYMENT`, `PAID`, `DELIVERY_PENDING`, `IN_DELIVERY`, `DELIVERED`, `CANCELLED` ; prix et libellé produits figés au moment de la commande ; migrations PostgreSQL ; commande vide impossible ; montant total calculé et vérifié.
- GF-38 — `POST /orders`, `GET /orders/{id}`, `GET /customers/{id}/orders` si utile au frontend ; identité client tirée du JWT ; un client ne peut pas consulter la commande d'un autre (`403`) ; OpenAPI à jour ; identifiant de commande stable.
- GF-39 — publie `OrderPlaced` ; consomme `CancelOrder` et `CompleteOrder` ; consommateurs idempotents (`eventId`) ; `correlationId` + `orderId` propagés ; messages non traitables → DLQ ; tests de doublons et redeliveries verts.
- GF-40 — tests unitaires (calcul), intégration PostgreSQL + RabbitMQ, tests d'autorisation ; Dockerfile, probes, métriques ; intégration Helm + GitHub Actions.

### 7.7 EP-04 — Saga

- **Objectif** : orchestrer paiement puis livraison via RabbitMQ, sans appel direct aux bases des autres services, avec compensations.
- **Resp.** : Alexis · **Stack** : `dotnet` · **Dépend de** : EP-03, EP-05, EP-06, GF-70.

| Clé | Type | Titre | Est. (j) | Dépend de | Sprint | Labels |
|---|---|---|---|---|---|---|
| GF-41 | Story | Modéliser la machine d'état de la Saga | 3 | GF-70, GF-39 | 2 | dotnet |
| GF-42 | Story | Implémenter les compensations | 3 | GF-41, GF-48, GF-51 | 2 | dotnet |
| GF-43 | Story | Fiabiliser la Saga (idempotence, reprise, tests) | 2 | GF-42 | 2 | dotnet |
| GF-44 | Task | Conteneuriser et intégrer la Saga (Helm, pipeline) | 1,5 | GF-43, GF-66 | 2 | infra |

**Critères d'acceptation**

- GF-41 — états définis, `orderId` comme identifiant de corrélation, état persistant en PostgreSQL, transitions nominales et d'échec définies, machine d'état documentée dans un diagramme (`docs/` ou `apis/`). Flux nominal : `OrderPlaced → InitiatePayment → PaymentAuthorized → CreateDelivery → DeliveryCreated → DeliveryCompleted → CompleteOrder`. La Saga n'a pas d'API ; si elle en expose une, elle revalide le JWT (signature, émetteur, expiration) : `401` sans jeton valide, `403` si le rôle ne convient pas.
- GF-42 — `PaymentFailed` traité ; `CancelOrder` publié en cas de refus définitif ; nombre de retries limité ; échec de création de livraison → état `MANUAL_INTERVENTION` ; transitions et raisons d'échec journalisées.
- GF-43 — le scénario nominal termine la commande ; le paiement refusé annule la commande ; une redelivery RabbitMQ ne déclenche **pas** deux paiements ni deux livraisons ; reprise correcte après redémarrage du pod.

### 7.8 EP-05 — Payment

- **Objectif** : paiement pilotable en démo — provider Mock local déterministe + Stripe Sandbox — piloté par la Saga.
- **Resp.** : Lukas · **Stack** : `django` · **Dépend de** : GF-70, GF-72, GF-41, GF-67 (Secret Stripe).

| Clé | Type | Titre | Est. (j) | Dépend de | Sprint | Labels |
|---|---|---|---|---|---|---|
| GF-45 | Story | Abstraction de paiement (`PaymentProvider`) | 1,5 | GF-72 | 1 | django |
| GF-46 | Story | `MockPaymentProvider` (succès / refus / timeout déterministes) | 2 | GF-45 | 1 | django |
| GF-47 | Story | `StripePaymentProvider` (Sandbox uniquement) | 3 | GF-45, GF-67 | 3 | django |
| GF-48 | Story | Intégrer Payment Service à la Saga | 2 | GF-46, GF-41 | 2 | django |
| GF-49 | Task | Conteneuriser et superviser Payment Service | 1,5 | GF-48, GF-66 | 2 | infra |

**Critères d'acceptation**

- GF-45 — interface `PaymentProvider` ; réponse commune succès/refus/erreur ; **aucun** numéro de carte enregistré ; seules références techniques, montants et statuts persistés ; migrations PostgreSQL.
- GF-46 — scénarios succès, refus et timeout/indisponibilité déterministes ; provider sélectionné par configuration ; tests sans dépendance Internet ; le parcours complet fonctionne sans Stripe.
- GF-47 — Stripe **Sandbox/Test** exclusivement ; clés injectées via Secret ; création de la demande + vérification du statut ; signature des webhooks vérifiée si webhooks utilisés ; double paiement empêché par clé d'idempotence ; repli rapide vers le Mock.
- GF-48 — consomme `InitiatePayment` ; publie `PaymentAuthorized` / `PaymentFailed` ; lien `orderId` + `correlationId` conservé ; retries sans double paiement ; les deux providers testés.
- GF-49 — Dockerfile ; probes ; métriques succès/refus/latence ; logs sans donnée sensible ; Helm + GitHub Actions ; tests unitaires et d'intégration.

### 7.9 EP-06 — Delivery

- **Objectif** : missions de livraison, suivi GPS GeoJSON dans MongoDB, suivi temps réel côté client, itinéraire de démonstration simulé.
- **Resp.** : Lukas · **Stack** : `django` (+ MongoDB) · **Dépend de** : GF-41, GF-70, GF-28/GF-32.

| Clé | Type | Titre | Est. (j) | Dépend de | Sprint | Labels |
|---|---|---|---|---|---|---|
| GF-50 | Spike | Choix de la techno temps réel (WebSocket / SSE / polling) | 0,5 | — | 0 | — |
| GF-51 | Story | Gérer les missions de livraison | 3 | GF-70 | 2 | django |
| GF-52 | Story | Suivi GPS dans MongoDB (GeoJSON, index `2dsphere`) | 3 | GF-51, GF-72 | 2 | django |
| GF-53 | Story | Suivi temps réel de la livraison | 2,5 | GF-50, GF-52, GF-32 | 3 | django |
| GF-54 | Story | Fournir un itinéraire de démonstration | 2 | GF-51 | 3 | django |
| GF-55 | Task | Tester et conteneuriser Delivery Service | 2,5 | GF-52, GF-66 | 2 | infra |

**Critères d'acceptation**

- GF-50 — décision tracée (Story GF-53) : techno retenue, raison, impact sur la gateway ; fallback polling prévu.
- GF-51 — mission créée à partir de `CreateDelivery` ; statuts `AVAILABLE`, `ACCEPTED`, `PICKED_UP`, `IN_TRANSIT`, `DELIVERED` ; missions disponibles exposées au livreur ; acceptation possible ; **deux livreurs ne peuvent pas accepter la même mission** ; publie `DeliveryCreated` et `DeliveryCompleted`. Delivery revalide le JWT (signature, émetteur, expiration) et réserve les missions au rôle `COURIER` : `401` sans jeton valide, `403` pour un autre rôle ; un livreur ne voit que les missions disponibles et les siennes.
- GF-52 — collections livraison + positions ; positions au format GeoJSON ; index géospatial `2dsphere` ; heure + livreur conservés par position ; dernière position exposée ; envoi de position réservé au rôle `COURIER` ; un livreur ne peut pas modifier une autre mission ; plusieurs positions successives forment un historique.
- GF-53 — flux raccordé à la gateway avec authentification ; dernière position diffusée au frontend client ; fallback par polling ; test de reconnexion.
- GF-54 — route simulée avec liste ordonnée de coordonnées ; départ, destination et trajet affichables ; progression de la position le long du trajet ; fonctionne sans fournisseur cartographique externe.
- GF-55 — tests du cycle de vie d'une mission, test de concurrence à l'acceptation, tests MongoDB + index, test du flux RabbitMQ, test de sécurité livreur ; Dockerfile, probes, métriques, Helm, pipeline.

### 7.10 EP-07 — Web Client

- **Objectif** : passer une commande de bout en bout depuis un navigateur, sans appel manuel à l'API, et suivre la livraison.
- **Resp.** : Alexis · **Stack** : `react` · **Dépend de** : GF-35, GF-38, GF-29, GF-52/GF-53.

| Clé | Type | Titre | Est. (j) | Dépend de | Sprint | Labels |
|---|---|---|---|---|---|---|
| GF-56 | Story | Construire le parcours client minimal | 5 | GF-35, GF-38, GF-29 | 1 → 3 | react |
| GF-57 | Task | Tester et livrer le frontend web | 2,5 | GF-56, GF-66 | 3 | react, infra |

**Critères d'acceptation**

- GF-56 — connexion + récupération/conservation sécurisée du token ; liste des restaurants, menu, panier local, récapitulatif, validation, création de commande ; sélection Stripe Sandbox / Mock si le choix est exposé ; affichage du statut de commande et du statut/position de livraison ; gestion des erreurs et des états de chargement. Un utilisateur passe une commande sans appel manuel à l'API ; le statut final `DELIVERED` est visible ; les routes protégées exigent une authentification.
- GF-57 — tests des composants critiques + test du parcours de commande + vérifications d'accessibilité de base, verts en CI ; Dockerfile ; configuration par environnement ; déploiement Helm ; intégration GitHub Actions.

### 7.11 EP-08 — Mobile Livreur

- **Objectif** : application Android installée, faite avec Capacitor et React (livret Scrum, D-60), permettant de récupérer une mission, suivre un itinéraire, émettre des positions GPS et confirmer la livraison.
- **Resp.** : Gabriel (D-03) · **Stack** : `mobile` · **Dépend de** : GF-51, GF-52, GF-54, GF-29.

| Clé | Type | Titre | Est. (j) | Dépend de | Sprint | Labels |
|---|---|---|---|---|---|---|
| GF-58 | Spike | Valider l'approche mobile (Capacitor, D-60) avec l'intervenant | 0,5 | — | 0 | mobile |
| GF-59 | Story | Construire le parcours livreur minimal | 6 | GF-51, GF-52, GF-29 | 2 → 3 | mobile |
| GF-60 | Task | Tester et préparer la démonstration mobile | 2 | GF-59, GF-54 | 3 | mobile |

**Critères d'acceptation**

- GF-58 — décision tracée : Capacitor à la place d'Expo (D-60), avec l'accord de l'intervenant (31/12/2026) ; une simple page responsive n'est **pas** retenue sans validation explicite.
- GF-59 — app Android (Capacitor) : connexion livreur, liste des missions disponibles, détail d'une mission, acceptation, bouton de récupération, affichage de l'itinéraire, émission réelle ou simulée des positions GPS, affichage de la progression, bouton de confirmation de livraison, gestion de la perte de connexion. Le livreur récupère une commande créée depuis le web ; une mission ne peut être acceptée qu'une fois ; le déplacement est visible côté client ; le livreur peut clôturer la livraison.
- GF-60 — test sur émulateur ou appareil physique ; validation du GPS simulé, de l'authentification, des changements de statut ; appareil/émulateur de secours prêt ; documentation de lancement.

### 7.12 EP-09 — Notification bonus

- **Objectif** : prouver qu'un microservice **Spring Boot** consomme réellement RabbitMQ et, en bonus, envoie un email Mailjet.
- **Resp.** : SB · **Dépend de** : GF-70, GF-28, GF-67. N'attend pas GF-76 (D-46).

| Clé | Type | Titre | Est. (j) | Dépend de | Sprint | Labels |
|---|---|---|---|---|---|---|
| GF-61 | Story | Consumer RabbitMQ Notification Service | 1,5 | GF-70 | 3 | spring |
| GF-62 | Story | Adapter Mailjet + template + provider simulé | 2 | GF-61, GF-67 | 3 | spring |
| GF-63 | Task | Conteneuriser et intégrer Notification Service (Helm, pipeline) | 1 | GF-62, GF-66 | 3 | infra |

**Critères d'acceptation**

- GF-61 — consomme au moins un événement (`OrderPlaced` ou `DeliveryCompleted`) ; consumer idempotent (`eventId`) ; DLQ configurée ; le service démarre dans Minikube et le message consommé est visible dans les logs/métriques.
- GF-62 — provider `mock` par défaut, `mailjet` par configuration ; e-mail « commande reçue » rendu depuis un template (« annulée » et « livrée » : GF-100) ; clés Mailjet via Secret ; tests sans accès réseau ; aucun SMS ni push.
- GF-63 — Dockerfile, probes, métriques ; chart Helm ; raccordement RabbitMQ documenté ; pipeline verte.

### 7.13 EP-10 — Plateforme

- **Objectif** : Minikube reproductible, déploiement Helm de tout le système, pipeline CI/CD complète, secrets hors Git.
- **Resp.** : SB.

| Clé | Type | Titre | Est. (j) | Dépend de | Sprint | Labels |
|---|---|---|---|---|---|---|
| GF-64 | Story | Bootstrap Minikube + Metrics Server + documentation | 1,5 | — | 0 | infra |
| GF-65 | Story | Umbrella chart Helm + sous-charts par service | 3 | GF-64 | 0 | infra |
| GF-66 | Story | Pipeline GitHub Actions (CI + CD + scénario d'échec) | 2 | GF-64 | 0 | infra |
| GF-67 | Story | Gestion des secrets (Keycloak, Mailjet, Stripe) | 1 | GF-65 | 3 | infra |
| GF-68 | Task | Configurer HPA + requests/limits pour la cible de charge | 1 | GF-65, GF-77 | 4 | infra |
| GF-69 | Spike | Deuxième solution CI/CD (GitLab CI / Jenkins / validation intervenant) | 0,5 | GF-66 | 0 | infra |

**Critères d'acceptation**

- GF-64 — un script/`make` démarre Minikube avec les addons requis (`metrics-server`) ; limites de ressources et étapes documentées ; répétable sur la machine de soutenance.
- GF-65 — `helm upgrade --install goodfood infra/helm` déploie tous les services présents ; valeurs par environnement ; rollouts `Ready`.
- GF-66 — `ci.yml` (build/test/lint multi-stack), `security.yml` (secrets/deps/images), `sonar.yml` (Quality Gate), `cd.yml` (images GHCR + déploiement Minikube), `demo-failure.yml` ; **un scénario de réussite et un scénario d'échec** démontrables (cf. [ci-cd](ci-cd.md)).
- GF-67 — secrets créés dans Minikube hors Git ; procédure documentée ; Gitleaks vert ; aucun secret dans l'historique.
- GF-69 — décision écrite dans le livret Scrum : seconde solution retenue et cadrée, ou validation formelle de l'intervenant qu'une seule suffit.

### 7.14 EP-11 — Qualité et sécurité

- **Objectif** : contrats stables entre les 3 stacks, données cloisonnées, stratégie de tests outillée, Sonar bloquant, scans de sécurité, parcours e2e automatisé.
- **Resp.** : Équipe (référent technique + référent qualité/sécurité).

| Clé | Type | Titre | Est. (j) | Dépend de | Sprint | Labels |
|---|---|---|---|---|---|---|
| GF-70 | Story | Définir les contrats RabbitMQ (AsyncAPI + schémas JSON versionnés) | 2,5 | — | 0 | infra |
| GF-71 | Story | Contrats REST OpenAPI versionnés + tests de contrat | 1,5 | — | 0 | infra |
| GF-72 | Story | Organiser les données (schéma + compte PostgreSQL par service, MongoDB, reset démo) | 2 | — | 0 | infra |
| GF-73 | Story | Définir et outiller la stratégie de tests | 1 | GF-66 | 3 | infra |
| GF-74 | Story | Mettre en place la qualité du code (Sonar + Quality Gate bloquant) | 1,5 | GF-66 | 3 | infra |
| GF-75 | Story | Appliquer la politique de sécurité (scans, branches, permissions, rôles, journalisation) | 2 | GF-66 | 3 | infra |
| GF-76 | Task | Automatiser le test de parcours complet (`tests/end-to-end/run.sh`) | 2 | GF-56, GF-59, GF-42 | 4 | infra |

**Critères d'acceptation**

- GF-70 — exchanges et routing keys nommés ; événements décrits en AsyncAPI sous `apis/asyncapi/` ; schémas JSON versionnés ; enveloppe imposée `eventId`, `eventType`, `eventVersion`, `correlationId`, `orderId`, `occurredAt` ; politiques de retry et dead-letter queues définies ; exemples de messages fournis ; compatibilité Django / .NET / Spring testée.
- GF-71 — chaque API exposée a son contrat OpenAPI sous `apis/openapi/` ; tests de contrat en CI ; changement cassant = revue obligatoire.
- GF-72 — 1 schéma/base + 1 compte PostgreSQL par service ; lectures directes inter-services interdites ; migrations automatisées ; MongoDB préparé pour Delivery ; réinitialisation des données de démonstration scriptée ; sauvegarde minimale documentée.
- GF-73 — inventaire des tests unitaires par service, tests d'intégration base/broker, tests de contrat, test end-to-end, test de charge ; chaque test placé dans la pipeline ; critères bloquants fixés.
- GF-74 — SonarQube/SonarCloud analyse Java + C# + JS/TS ; Quality Gate défini ; **merge bloqué** si le gate échoue ; anomalies bloquantes traitées ; capture du score préparée.
- GF-75 — scans dépendances + images Docker + secrets actifs en CI ; branches et PR protégées ; permissions GitHub Actions minimales ; aucun secret dans Git ; rôles Keycloak vérifiés ; actions sensibles journalisées ; scénario « secret détecté / scan en échec » prêt pour la soutenance.
- GF-76 — depuis un environnement vierge : création des utilisateurs Keycloak, chargement du catalogue, passage d'une commande, paiement Mock validé, création + acceptation de la livraison, transmission des positions, livraison, clôture de la Saga vérifiée, email bonus vérifié si Notification Service actif. Exécutable en une commande et branché dans `cd.yml`.

### 7.15 EP-12 — Observabilité

- **Objectif** : métriques par stack, dashboards Grafana lisibles en soutenance, démonstration du scaling (HPA) et de la résilience.
- **Resp.** : développeur Spring Boot (D-07) · **Dépend de** : EP-10, EP-02/EP-03.

| Clé | Type | Titre | Est. (j) | Dépend de | Sprint | Labels |
|---|---|---|---|---|---|---|
| GF-77 | Story | Exposer les métriques de chaque stack | 2 | GF-36, GF-40 | 3 | infra |
| GF-78 | Story | Déployer Prometheus + Grafana (`infra/monitoring`) | 1,5 | GF-65 | 3 | infra |
| GF-79 | Story | Construire les dashboards Grafana | 2 | GF-77, GF-78 | 3 | infra |
| GF-80 | Story | Démontrer le scaling (HPA + test de charge) | 2 | GF-68, GF-79 | 4 | infra |
| GF-81 | Task | Démontrer la résilience (kill pod, redelivery, idempotence) | 1 | GF-80, GF-43 | 4 | infra |

**Critères d'acceptation**

- GF-77 — chaque service expose ses métriques (latence, requêtes, erreurs) au format Prometheus ; scrape configuré.
- GF-78 — Prometheus et Grafana déployés dans Minikube ; datasource Prometheus branchée ; accès documenté.
- GF-79 — dashboards : requêtes/erreurs/latences, pods et leur consommation, métier (commandes, paiements, livraisons) ; un tableau de bord unique lisible pendant la soutenance.
- GF-80 — Metrics Server installé ; cible = Catalog Service (D-50) ; requests/limits CPU/mémoire définis ; HPA configuré ; script de charge sous `tests/performance/` ; passage d'un pod à plusieurs **puis** retour au minimum démontré ; captures conservées en secours.
- GF-81 — redémarrage d'un pod en plein flux → reprise Kubernetes vérifiée ; redelivery RabbitMQ observée ; idempotence empêche le doublon ; limites du POC documentées. Keycloak arrêté : un jeton déjà émis passe, une nouvelle connexion reçoit `503` ; pod de la gateway supprimé : Kubernetes le relance et le service revient (ISOL-5) ; de l'extérieur du cluster, seule la gateway répond (RES-1).

### 7.16 EP-13 — Démonstration

- **Objectif** : scénarios répétés, dossier de preuves complet, soutenance chronométrée avec plan de secours.
- **Resp.** : Équipe.

| Clé | Type | Titre | Est. (j) | Dépend de | Sprint | Labels |
|---|---|---|---|---|---|---|
| GF-82 | Story | Scénario nominal scripté et répété | 1,5 | GF-76, GF-80 | 4 | — |
| GF-83 | Story | Scénarios d'échec scriptés et répétés | 1,5 | GF-75, GF-81 | 4 | — |
| GF-84 | Task | Constituer le dossier de preuves | 1,5 | GF-82, GF-83 | 4 | — |
| GF-85 | Task | Répétition générale de la soutenance | 1 | GF-84 | 4 | — |

**Critères d'acceptation**

- GF-82 — 11 étapes déroulées : pipeline lancée, architecture cible vs réelle, connexion client, commande, paiement réussi, récupération mobile, GPS, livraison, Saga terminée, Minikube/Grafana/pipeline verts, Mailjet si bonus disponible.
- GF-83 — 4 scénarios rejouables : paiement refusé avec le Mock, pipeline bloquée par un test ou le Quality Gate, redémarrage d'un pod, redelivery RabbitMQ sans doublon.
- GF-84 — captures Jira, historique Git + PR, résultats Sonar, résultats des scans, résultats de tests, dashboard Grafana, HPA avant/pendant/après, architecture cible et réelle, liste des écarts vs PowerPoint, axes d'amélioration, vidéo/captures de secours.
- GF-85 — parole répartie, présentation chronométrée (majorité du temps sur la démo), toutes les machines et connexions testées, scénarios d'échec répétés, plan de secours prêt, questions techniques probables préparées.

### 7.17 Répartition par sprint (rappel)

| Sprint | Contenu backlog |
|---|---|
| Sprint 0 | EP-00 (tout), GF-28, GF-64-66, GF-69, GF-70-72, GF-50, GF-58 |
| Sprint 1 | GF-34-36, GF-37-40, GF-45-46, GF-29-31, GF-56 (démarrage) |
| Sprint 2 | GF-41-44, GF-48-49, GF-51-52, GF-55, GF-32, GF-59 (démarrage) |
| Sprint 3 | GF-47, GF-53-54, GF-57, GF-60, GF-61-63, GF-73-75, GF-77-79 |
| Sprint 4 | GF-33, GF-67-68, GF-76, GF-80-81, GF-82-85 |

### 7.18 Hors POC (label `hors-poc`)

À créer en Jira uniquement pour tracer la cible et les écarts (§4) : Customer Service, Restaurant Service, Local Assortment Service, Preparation Service, Complaint Service, Supplier Service, Reservation Service, Integration Hub, comptabilité, ELK, aide à la décision, migration du legacy, fournisseur cloud, HA multi-cluster.
