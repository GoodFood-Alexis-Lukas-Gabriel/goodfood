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
- le travail restant à répartir entre les deux autres développeurs ;
- les exigences de qualité et le pilotage du projet.

## 2. Prérequis obligatoires du POC

La démonstration doit impérativement contenir :

1. un backend en microservices utilisant trois technologies :
   - Spring Boot ;
   - Jakarta EE ;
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
| Catalog Service | Lister restaurants, menus, produits, prix et disponibilités préchargés | PostgreSQL | Jakarta EE ou ASP.NET Core | À répartir |
| Order Service | Gérer un panier minimal, créer une commande et exposer son statut | PostgreSQL | Jakarta EE ou ASP.NET Core | À répartir |
| Saga Orchestrator | Coordonner paiement et livraison, conserver l'état de la Saga et déclencher les compensations | PostgreSQL | Jakarta EE ou ASP.NET Core | À répartir |
| Payment Service | Exécuter un paiement avec Stripe Sandbox ou le Mock local, publier succès ou échec | PostgreSQL | Jakarta EE ou ASP.NET Core | À répartir |
| Delivery Service | Créer et affecter une mission, recevoir le GPS, exposer le suivi et confirmer la livraison | MongoDB | Jakarta EE ou ASP.NET Core | À répartir |

Les cinq services ci-dessus forment le cœur fonctionnel minimum.

Les deux développeurs restants devront répartir ces services en utilisant les deux stacks encore disponibles :

- Jakarta EE ;
- ASP.NET Core/C#.

Aucune attribution individuelle n'est décidée dans ce document.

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
- Redis (A voir, si temps dispo, implementer redis);
- ELK ;
- aide à la décision ;
- migration du legacy ;
- fournisseur cloud ;
- haute disponibilité multi-cluster.

## 5. Points restant à décider en équipe

1. Répartition des cinq services obligatoires entre les deux développeurs.
2. Choix du runtime Jakarta EE.
3. Répartition des applications React Web et React Native.
4. Technologie temps réel de Delivery Service.
5. Provider d'itinéraire simulé.
6. Responsable de RabbitMQ et des contrats AsyncAPI.
7. Responsable de Prometheus/Grafana et du test de charge.
8. Organisation de la deuxième solution CI/CD demandée dans la consigne écrite.

## 6. Point de vigilance

Mailjet est un bonus métier, mais Notification Service ne doit pas être la seule preuve fragile de la présence de Spring Boot.

Pour sécuriser la démonstration des trois technologies :

- Spring Cloud Gateway doit être présenté comme une application Spring Boot exécutée dans Minikube ;
- Notification Service doit être démarré et consommer au moins un événement ;
- au moins un service Jakarta EE et un service ASP.NET Core doivent participer au parcours principal.

La consigne écrite demande également deux solutions CI/CD. GitHub Actions est la solution retenue pour GoodFood, mais une seconde solution reste à définir ou à faire valider comme non nécessaire par l'intervenant.

## 7. Backlog Jira détaillé

Décomposition des Epics (voir [pilotage](pilotage-soutenance.md#tâche--structurer-le-backlog-jira)) en Stories et Tasks
prêtes à saisir. Les breakdowns métier proviennent du [plan de réalisation](plan-realisation.md)
et de l'[intégration/qualité/exploitation](qualite-exploitation.md).

### 7.1 Conventions

- **Clés** : indicatives et groupées par Epic (`GF-2xx` = EP-02…). Jira renumérotera séquentiellement à la création ; conserver le mapping dans le champ *Summary* ou un label le temps de la bascule.
- **Types** : `Story` (valeur démontrable), `Task` (travail technique sans démo directe), `Spike` (décision à instruire, boîte de temps).
- **Estimation** : en **jours-homme** (j). Valeurs initiales à re-challenger en Sprint 0 (planning poker). Total POC ≈ **130 j** pour 3 développeurs sur 5 sprints.
- **Resp.** : `SB` = développeur Spring Boot (lot fixe) · `D2/D3` = à répartir entre les deux autres · `Équipe` = responsabilité partagée.
- **Labels** (jeu figé) : `spring`, `jakarta`, `dotnet`, `react`, `mobile`, `infra`. `jakarta|dotnet` = stack backend encore à décider (point §5.1).
- **Definition of Ready / Definition of Done** : celles du [pilotage](pilotage-soutenance.md#tâche--définir-la-definition-of-done). Une Story de service n'est `Done` que si l'image Docker est construite, les probes + métriques existent et le composant se déploie dans Minikube.

### 7.2 Synthèse

| Epic | Titre | Resp. | Est. (j) | Sprints |
|---|---|---|---|---|
| EP-00 | Pilotage et Scrum | Équipe | 6,5 | 0 → 4 |
| EP-01 | Gateway et Auth | SB | 10 | 0 → 2 |
| EP-02 | Catalog | D2/D3 | 7 | 1 |
| EP-03 | Order | D2/D3 | 9,5 | 1 |
| EP-04 | Saga | D2/D3 | 9,5 | 2 |
| EP-05 | Payment | D2/D3 | 10 | 1 → 3 |
| EP-06 | Delivery | D2/D3 | 13,5 | 0 → 3 |
| EP-07 | Web Client | D2/D3 | 7,5 | 1 → 3 |
| EP-08 | Mobile Livreur | D2/D3 | 8,5 | 0 → 3 |
| EP-09 | Notification bonus | SB | 4,5 | 3 |
| EP-10 | Plateforme | SB | 9 | 0 → 4 |
| EP-11 | Qualité et sécurité | Équipe | 12,5 | 0 → 4 |
| EP-12 | Observabilité | D2/D3 | 8,5 | 3 → 4 |
| EP-13 | Démonstration | Équipe | 5,5 | 4 |

Priorisation : tout l'indispensable du parcours (§2) avant les bonus. Mailjet (EP-09) n'est planifié qu'après validation du parcours obligatoire de bout en bout (EP-11 / GF-1107).

### 7.3 EP-00 — Pilotage et Scrum

- **Objectif** : board Jira exploitable, cadre Scrum écrit, traçabilité et risques suivis pendant tout le POC.
- **Resp.** : Équipe (Scrum Master pilote).

| Clé | Type | Titre | Est. (j) | Dépend de | Sprint | Labels |
|---|---|---|---|---|---|---|
| GF-001 | Task | Créer et configurer le projet Jira | 1 | — | 0 | infra |
| GF-002 | Task | Structurer le backlog (ce document → Jira) | 1 | GF-001 | 0 | infra |
| GF-003 | Task | Désigner les rôles Scrum (PO, SM, référent technique, référent qualité/sécurité) | 0,5 | — | 0 | — |
| GF-004 | Task | Publier Definition of Ready + Definition of Done dans le repo | 0,5 | — | 0 | — |
| GF-005 | Task | Planifier les sprints 0 → 4 (objectifs mesurables, capacité) | 0,5 | GF-002 | 0 | — |
| GF-006 | Task | Ouvrir et tenir le registre des risques | 0,5 | — | 0 | — |
| GF-007 | Task | Créer et maintenir le livret Scrum | 1 | GF-003 | 0 → 4 | — |
| GF-008 | Task | Mettre en place la traçabilité Git ↔ Jira (clé dans branches/commits, PR liées, protection `main`, squash) | 0,5 | GF-001 | 0 | infra |
| GF-009 | Task | Mettre en place le suivi des obstacles dans Jira | 0,5 | GF-001 | 0 | — |

**Critères d'acceptation**

- GF-001 — types `Epic/Story/Task/Bug/Spike`, workflow `Backlog → Ready → In Progress → In Review → In Test → Done`, composants par service et par application, labels de stack créés, les 3 développeurs ont accès.
- GF-002 — chaque Epic EP-00 → EP-13 possède ses Stories/Tasks, avec critères d'acceptation, dépendances et estimation ; tâches hors POC (§4) identifiées par un label `hors-poc`.
- GF-007 — livret versionné (`docs/livret-scrum.md`) : composition/rôles, objectifs de sprint, captures du backlog, décisions, difficultés, actions correctives, résultats de Review/Rétro, évolution du périmètre.
- GF-008 — `main` protégée, ≥ 1 review obligatoire, checks CI requis, squash merge seul autorisé (cf. [ci-cd](ci-cd.md#3-protection-de-main)).

### 7.4 EP-01 — Gateway et Auth

- **Objectif** : point d'entrée unique sécurisé, Keycloak comme fournisseur d'identités, JWT validé à la gateway **et** dans chaque service.
- **Resp.** : SB · **Dépend de** : EP-10 (Minikube/Helm) pour le déploiement.

| Clé | Type | Titre | Est. (j) | Dépend de | Sprint | Labels |
|---|---|---|---|---|---|---|
| GF-101 | Story | Spring Cloud Gateway : routage 5 services, CORS, corrélation | 2 | GF-1002 | 0 → 1 | spring, infra |
| GF-102 | Story | Validation des JWT à la gateway | 2 | GF-101, GF-103 | 1 | spring |
| GF-103 | Story | Realm Keycloak de démonstration (rôles + utilisateurs) | 2 | GF-1001 | 1 | spring, infra |
| GF-104 | Story | Propagation du JWT aux microservices + règles d'accès client/livreur | 1,5 | GF-102 | 1 | spring |
| GF-105 | Task | Routage temps réel (WebSocket/SSE) pour Delivery Service via la gateway | 1,5 | GF-102, GF-603 | 2 | spring |
| GF-106 | Task | Documentation de lancement et de démonstration (gateway + auth) | 1 | GF-104 | 4 | — |

**Critères d'acceptation**

- GF-101 — routes `/catalog/**`, `/orders/**`, `/payments/**`, `/delivery/**`, `/saga/**` résolues vers les services ; en-tête `X-Correlation-Id` généré s'il est absent et propagé ; CORS ouvert pour l'origine de l'app web.
- GF-102 — JWKS Keycloak configuré ; token absent/expiré/invalide → `401` ; token valide → requête transmise ; endpoint `/actuator/health` de la gateway `UP` dans Minikube.
- GF-103 — realm `goodfood` importable (`infra/keycloak/realm-export.json`) ; rôles `CUSTOMER`, `COURIER`, `ADMIN` ; utilisateurs `demo-client`, `demo-livreur`, `demo-admin` ; clients OIDC pour web (public/PKCE) et mobile.
- GF-104 — les microservices reçoivent et re-valident le JWT ; `/delivery/missions/**` réservé `COURIER` ; consultation d'une commande réservée au `CUSTOMER` propriétaire ; `403` sinon.
- GF-105 — canal temps réel traverse la gateway avec authentification ; testé avec un client (navigateur ou script) ; fallback documenté.

### 7.5 EP-02 — Catalog

- **Objectif** : catalogue minimal préchargé permettant de composer une commande complète.
- **Resp.** : D2/D3 · **Stack** : `jakarta|dotnet` · **Dépend de** : GF-1103 (schéma/compte PostgreSQL), GF-101 (routage), GF-1102 (OpenAPI).

| Clé | Type | Titre | Est. (j) | Dépend de | Sprint | Labels |
|---|---|---|---|---|---|---|
| GF-201 | Story | Modèle minimal du catalogue (`Restaurant`, `Product`, `MenuItem`) | 2 | GF-1103 | 1 | jakarta\|dotnet |
| GF-202 | Story | API Catalogue (REST + OpenAPI) | 3 | GF-201, GF-101 | 1 | jakarta\|dotnet |
| GF-203 | Task | Tester et conteneuriser Catalog Service | 2 | GF-202, GF-1003 | 1 | infra |

**Critères d'acceptation**

- GF-201 — au moins 1 restaurant et plusieurs produits ; prix et disponibilités portés par le modèle ; jeu de données de démonstration reproductible et **recréé automatiquement** sur environnement vierge (seed idempotent + migrations PostgreSQL) ; note documentée : Restaurant Service et Local Assortment Service hors POC.
- GF-202 — `GET /restaurants`, `GET /restaurants/{id}`, `GET /restaurants/{id}/menu`, endpoint de santé ; routes protégées par JWT ; erreurs HTTP homogènes (problem+json) ; contrat OpenAPI versionné sous `apis/openapi/` ; l'app React peut afficher un restaurant et son menu via la gateway.
- GF-203 — tests unitaires (règles de disponibilité) + tests d'intégration API/PostgreSQL + test de validation JWT, verts en CI ; Dockerfile ; probes `live`/`ready` ; métriques exposées ; service intégré au chart Helm et détecté par `ci.yml`.

### 7.6 EP-03 — Order

- **Objectif** : créer une commande à partir du panier React, en figer le contenu et exposer son statut pendant toute la démo.
- **Resp.** : D2/D3 · **Stack** : `jakarta|dotnet` · **Dépend de** : GF-1101 (contrats RabbitMQ), GF-1103, GF-101.

| Clé | Type | Titre | Est. (j) | Dépend de | Sprint | Labels |
|---|---|---|---|---|---|---|
| GF-301 | Story | Modèle de commande minimale + statuts | 2 | GF-1103 | 1 | jakarta\|dotnet |
| GF-302 | Story | API Commande (création, consultation, cloisonnement client) | 3 | GF-301, GF-101 | 1 | jakarta\|dotnet |
| GF-303 | Story | Intégration Order Service à RabbitMQ | 2,5 | GF-301, GF-1101 | 1 | jakarta\|dotnet |
| GF-304 | Task | Tester et conteneuriser Order Service | 2 | GF-302, GF-303, GF-1003 | 1 | infra |

**Critères d'acceptation**

- GF-301 — modèles `Order`, `OrderItem`, `OrderStatus` ; statuts `PENDING_PAYMENT`, `PAID`, `DELIVERY_PENDING`, `IN_DELIVERY`, `DELIVERED`, `CANCELLED` ; prix et libellé produits figés au moment de la commande ; migrations PostgreSQL ; commande vide impossible ; montant total calculé et vérifié.
- GF-302 — `POST /orders`, `GET /orders/{id}`, `GET /customers/{id}/orders` si utile au frontend ; identité client tirée du JWT ; un client ne peut pas consulter la commande d'un autre (`403`) ; OpenAPI à jour ; identifiant de commande stable.
- GF-303 — publie `OrderPlaced` ; consomme `CancelOrder` et `CompleteOrder` ; consommateurs idempotents (`eventId`) ; `correlationId` + `orderId` propagés ; messages non traitables → DLQ ; tests de doublons et redeliveries verts.
- GF-304 — tests unitaires (calcul), intégration PostgreSQL + RabbitMQ, tests d'autorisation ; Dockerfile, probes, métriques ; intégration Helm + GitHub Actions.

### 7.7 EP-04 — Saga

- **Objectif** : orchestrer paiement puis livraison via RabbitMQ, sans appel direct aux bases des autres services, avec compensations.
- **Resp.** : D2/D3 · **Stack** : `jakarta|dotnet` · **Dépend de** : EP-03, EP-05, EP-06, GF-1101.

| Clé | Type | Titre | Est. (j) | Dépend de | Sprint | Labels |
|---|---|---|---|---|---|---|
| GF-401 | Story | Modéliser la machine d'état de la Saga | 3 | GF-1101, GF-303 | 2 | jakarta\|dotnet |
| GF-402 | Story | Implémenter les compensations | 3 | GF-401, GF-504, GF-601 | 2 | jakarta\|dotnet |
| GF-403 | Story | Fiabiliser la Saga (idempotence, reprise, tests) | 2 | GF-402 | 2 | jakarta\|dotnet |
| GF-404 | Task | Conteneuriser et intégrer la Saga (Helm, pipeline) | 1,5 | GF-403, GF-1003 | 2 | infra |

**Critères d'acceptation**

- GF-401 — états définis, `orderId` comme identifiant de corrélation, état persistant en PostgreSQL, transitions nominales et d'échec définies, machine d'état documentée dans un diagramme (`docs/` ou `apis/`). Flux nominal : `OrderPlaced → InitiatePayment → PaymentAuthorized → CreateDelivery → DeliveryCreated → DeliveryCompleted → CompleteOrder`.
- GF-402 — `PaymentFailed` traité ; `CancelOrder` publié en cas de refus définitif ; nombre de retries limité ; échec de création de livraison → état `MANUAL_INTERVENTION` ; transitions et raisons d'échec journalisées.
- GF-403 — le scénario nominal termine la commande ; le paiement refusé annule la commande ; une redelivery RabbitMQ ne déclenche **pas** deux paiements ni deux livraisons ; reprise correcte après redémarrage du pod.

### 7.8 EP-05 — Payment

- **Objectif** : paiement pilotable en démo — provider Mock local déterministe + Stripe Sandbox — piloté par la Saga.
- **Resp.** : D2/D3 · **Stack** : `jakarta|dotnet` · **Dépend de** : GF-1101, GF-1103, GF-401, GF-1004 (Secret Stripe).

| Clé | Type | Titre | Est. (j) | Dépend de | Sprint | Labels |
|---|---|---|---|---|---|---|
| GF-501 | Story | Abstraction de paiement (`PaymentProvider`) | 1,5 | GF-1103 | 1 | jakarta\|dotnet |
| GF-502 | Story | `MockPaymentProvider` (succès / refus / timeout déterministes) | 2 | GF-501 | 1 | jakarta\|dotnet |
| GF-503 | Story | `StripePaymentProvider` (Sandbox uniquement) | 3 | GF-501, GF-1004 | 3 | jakarta\|dotnet |
| GF-504 | Story | Intégrer Payment Service à la Saga | 2 | GF-502, GF-401 | 2 | jakarta\|dotnet |
| GF-505 | Task | Conteneuriser et superviser Payment Service | 1,5 | GF-504, GF-1003 | 2 | infra |

**Critères d'acceptation**

- GF-501 — interface `PaymentProvider` ; réponse commune succès/refus/erreur ; **aucun** numéro de carte enregistré ; seules références techniques, montants et statuts persistés ; migrations PostgreSQL.
- GF-502 — scénarios succès, refus et timeout/indisponibilité déterministes ; provider sélectionné par configuration ; tests sans dépendance Internet ; le parcours complet fonctionne sans Stripe.
- GF-503 — Stripe **Sandbox/Test** exclusivement ; clés injectées via Secret ; création de la demande + vérification du statut ; signature des webhooks vérifiée si webhooks utilisés ; double paiement empêché par clé d'idempotence ; repli rapide vers le Mock.
- GF-504 — consomme `InitiatePayment` ; publie `PaymentAuthorized` / `PaymentFailed` ; lien `orderId` + `correlationId` conservé ; retries sans double paiement ; les deux providers testés.
- GF-505 — Dockerfile ; probes ; métriques succès/refus/latence ; logs sans donnée sensible ; Helm + GitHub Actions ; tests unitaires et d'intégration.

### 7.9 EP-06 — Delivery

- **Objectif** : missions de livraison, suivi GPS GeoJSON dans MongoDB, suivi temps réel côté client, itinéraire de démonstration simulé.
- **Resp.** : D2/D3 · **Stack** : `jakarta|dotnet` (+ MongoDB) · **Dépend de** : GF-401, GF-1101, GF-101/GF-105.

| Clé | Type | Titre | Est. (j) | Dépend de | Sprint | Labels |
|---|---|---|---|---|---|---|
| GF-600 | Spike | Choix de la techno temps réel (WebSocket / SSE / polling) | 0,5 | — | 0 | — |
| GF-601 | Story | Gérer les missions de livraison | 3 | GF-1101 | 2 | jakarta\|dotnet |
| GF-602 | Story | Suivi GPS dans MongoDB (GeoJSON, index `2dsphere`) | 3 | GF-601, GF-1103 | 2 | jakarta\|dotnet |
| GF-603 | Story | Suivi temps réel de la livraison | 2,5 | GF-600, GF-602, GF-105 | 3 | jakarta\|dotnet |
| GF-604 | Story | Fournir un itinéraire de démonstration | 2 | GF-601 | 3 | jakarta\|dotnet |
| GF-606 | Task | Tester et conteneuriser Delivery Service | 2,5 | GF-602, GF-1003 | 2 | infra |

**Critères d'acceptation**

- GF-600 — décision tracée (Story GF-603) : techno retenue, raison, impact sur la gateway ; fallback polling prévu.
- GF-601 — mission créée à partir de `CreateDelivery` ; statuts `AVAILABLE`, `ACCEPTED`, `PICKED_UP`, `IN_TRANSIT`, `DELIVERED` ; missions disponibles exposées au livreur ; acceptation possible ; **deux livreurs ne peuvent pas accepter la même mission** ; publie `DeliveryCreated` et `DeliveryCompleted`.
- GF-602 — collections livraison + positions ; positions au format GeoJSON ; index géospatial `2dsphere` ; heure + livreur conservés par position ; dernière position exposée ; envoi de position réservé au rôle `COURIER` ; un livreur ne peut pas modifier une autre mission ; plusieurs positions successives forment un historique.
- GF-603 — flux raccordé à la gateway avec authentification ; dernière position diffusée au frontend client ; fallback par polling ; test de reconnexion.
- GF-604 — route simulée avec liste ordonnée de coordonnées ; départ, destination et trajet affichables ; progression de la position le long du trajet ; fonctionne sans fournisseur cartographique externe.
- GF-606 — tests du cycle de vie d'une mission, test de concurrence à l'acceptation, tests MongoDB + index, test du flux RabbitMQ, test de sécurité livreur ; Dockerfile, probes, métriques, Helm, pipeline.

### 7.10 EP-07 — Web Client

- **Objectif** : passer une commande de bout en bout depuis un navigateur, sans appel manuel à l'API, et suivre la livraison.
- **Resp.** : D2/D3 · **Stack** : `react` · **Dépend de** : GF-202, GF-302, GF-102, GF-602/GF-603.

| Clé | Type | Titre | Est. (j) | Dépend de | Sprint | Labels |
|---|---|---|---|---|---|---|
| GF-701 | Story | Construire le parcours client minimal | 5 | GF-202, GF-302, GF-102 | 1 → 3 | react |
| GF-702 | Task | Tester et livrer le frontend web | 2,5 | GF-701, GF-1003 | 3 | react, infra |

**Critères d'acceptation**

- GF-701 — connexion + récupération/conservation sécurisée du token ; liste des restaurants, menu, panier local, récapitulatif, validation, création de commande ; sélection Stripe Sandbox / Mock si le choix est exposé ; affichage du statut de commande et du statut/position de livraison ; gestion des erreurs et des états de chargement. Un utilisateur passe une commande sans appel manuel à l'API ; le statut final `DELIVERED` est visible ; les routes protégées exigent une authentification.
- GF-702 — tests des composants critiques + test du parcours de commande + vérifications d'accessibilité de base, verts en CI ; Dockerfile ; configuration par environnement ; déploiement Helm ; intégration GitHub Actions.

### 7.11 EP-08 — Mobile Livreur

- **Objectif** : application React Native/Expo permettant de récupérer une mission, suivre un itinéraire, émettre des positions GPS et confirmer la livraison.
- **Resp.** : D2/D3 · **Stack** : `mobile` · **Dépend de** : GF-601, GF-602, GF-604, GF-102.

| Clé | Type | Titre | Est. (j) | Dépend de | Sprint | Labels |
|---|---|---|---|---|---|---|
| GF-800 | Spike | Valider l'approche mobile (React Native/Expo) avec l'intervenant | 0,5 | — | 0 | mobile |
| GF-801 | Story | Construire le parcours livreur minimal | 6 | GF-601, GF-602, GF-102 | 2 → 3 | mobile |
| GF-802 | Task | Tester et préparer la démonstration mobile | 2 | GF-801, GF-604 | 3 | mobile |

**Critères d'acceptation**

- GF-800 — décision tracée : Expo confirmé (ou alternative validée) ; une simple page responsive n'est **pas** retenue sans validation explicite.
- GF-801 — app RN/Expo : connexion livreur, liste des missions disponibles, détail d'une mission, acceptation, bouton de récupération, affichage de l'itinéraire, émission réelle ou simulée des positions GPS, affichage de la progression, bouton de confirmation de livraison, gestion de la perte de connexion. Le livreur récupère une commande créée depuis le web ; une mission ne peut être acceptée qu'une fois ; le déplacement est visible côté client ; le livreur peut clôturer la livraison.
- GF-802 — test sur émulateur ou appareil physique ; validation du GPS simulé, de l'authentification, des changements de statut ; appareil/émulateur de secours prêt ; documentation de lancement.

### 7.12 EP-09 — Notification bonus

- **Objectif** : prouver qu'un microservice **Spring Boot** consomme réellement RabbitMQ et, en bonus, envoie un email Mailjet.
- **Resp.** : SB · **Dépend de** : GF-1101, GF-101, GF-1004. Planifié **après** GF-1107 (parcours obligatoire validé).

| Clé | Type | Titre | Est. (j) | Dépend de | Sprint | Labels |
|---|---|---|---|---|---|---|
| GF-901 | Story | Consumer RabbitMQ Notification Service | 1,5 | GF-1101 | 3 | spring |
| GF-902 | Story | Adapter Mailjet + template + provider simulé | 2 | GF-901, GF-1004 | 3 | spring |
| GF-903 | Task | Conteneuriser et intégrer Notification Service (Helm, pipeline) | 1 | GF-902, GF-1003 | 3 | infra |

**Critères d'acceptation**

- GF-901 — consomme au moins un événement (`OrderPlaced` ou `DeliveryCompleted`) ; consumer idempotent (`eventId`) ; DLQ configurée ; le service démarre dans Minikube et le message consommé est visible dans les logs/métriques.
- GF-902 — provider `mock` par défaut, `mailjet` par configuration ; email de confirmation rendu depuis un template ; clés Mailjet via Secret ; tests sans accès réseau ; aucun SMS ni push.
- GF-903 — Dockerfile, probes, métriques ; chart Helm ; raccordement RabbitMQ documenté ; pipeline verte.

### 7.13 EP-10 — Plateforme

- **Objectif** : Minikube reproductible, déploiement Helm de tout le système, pipeline CI/CD complète, secrets hors Git.
- **Resp.** : SB.

| Clé | Type | Titre | Est. (j) | Dépend de | Sprint | Labels |
|---|---|---|---|---|---|---|
| GF-1001 | Story | Bootstrap Minikube + Metrics Server + documentation | 1,5 | — | 0 | infra |
| GF-1002 | Story | Umbrella chart Helm + sous-charts par service | 3 | GF-1001 | 0 | infra |
| GF-1003 | Story | Pipeline GitHub Actions (CI + CD + scénario d'échec) | 2 | GF-1001 | 0 | infra |
| GF-1004 | Story | Gestion des secrets (Keycloak, Mailjet, Stripe) | 1 | GF-1002 | 3 | infra |
| GF-1005 | Task | Configurer HPA + requests/limits pour la cible de charge | 1 | GF-1002, GF-1201 | 4 | infra |
| GF-1006 | Spike | Deuxième solution CI/CD (GitLab CI / Jenkins / validation intervenant) | 0,5 | GF-1003 | 0 | infra |

**Critères d'acceptation**

- GF-1001 — un script/`make` démarre Minikube avec les addons requis (`metrics-server`) ; limites de ressources et étapes documentées ; répétable sur la machine de soutenance.
- GF-1002 — `helm upgrade --install goodfood infra/helm` déploie tous les services présents ; valeurs par environnement ; rollouts `Ready`.
- GF-1003 — `ci.yml` (build/test/lint multi-stack), `security.yml` (secrets/deps/images), `sonar.yml` (Quality Gate), `cd.yml` (images GHCR + déploiement Minikube), `demo-failure.yml` ; **un scénario de réussite et un scénario d'échec** démontrables (cf. [ci-cd](ci-cd.md)).
- GF-1004 — secrets créés dans Minikube hors Git ; procédure documentée ; Gitleaks vert ; aucun secret dans l'historique.
- GF-1006 — décision écrite dans le livret Scrum : seconde solution retenue et cadrée, ou validation formelle de l'intervenant qu'une seule suffit.

### 7.14 EP-11 — Qualité et sécurité

- **Objectif** : contrats stables entre les 3 stacks, données cloisonnées, stratégie de tests outillée, Sonar bloquant, scans de sécurité, parcours e2e automatisé.
- **Resp.** : Équipe (référent technique + référent qualité/sécurité).

| Clé | Type | Titre | Est. (j) | Dépend de | Sprint | Labels |
|---|---|---|---|---|---|---|
| GF-1101 | Story | Définir les contrats RabbitMQ (AsyncAPI + schémas JSON versionnés) | 2,5 | — | 0 | infra |
| GF-1102 | Story | Contrats REST OpenAPI versionnés + tests de contrat | 1,5 | — | 0 | infra |
| GF-1103 | Story | Organiser les données (schéma + compte PostgreSQL par service, MongoDB, reset démo) | 2 | — | 0 | infra |
| GF-1104 | Story | Définir et outiller la stratégie de tests | 1 | GF-1003 | 3 | infra |
| GF-1105 | Story | Mettre en place la qualité du code (Sonar + Quality Gate bloquant) | 1,5 | GF-1003 | 3 | infra |
| GF-1106 | Story | Appliquer la politique de sécurité (scans, branches, permissions, rôles, journalisation) | 2 | GF-1003 | 3 | infra |
| GF-1107 | Task | Automatiser le test de parcours complet (`tests/end-to-end/run.sh`) | 2 | GF-701, GF-801, GF-402 | 4 | infra |

**Critères d'acceptation**

- GF-1101 — exchanges et routing keys nommés ; événements décrits en AsyncAPI sous `apis/asyncapi/` ; schémas JSON versionnés ; enveloppe imposée `eventId`, `eventType`, `eventVersion`, `correlationId`, `orderId`, `occurredAt` ; politiques de retry et dead-letter queues définies ; exemples de messages fournis ; compatibilité Jakarta EE / .NET / Spring testée.
- GF-1102 — chaque API exposée a son contrat OpenAPI sous `apis/openapi/` ; tests de contrat en CI ; changement cassant = revue obligatoire.
- GF-1103 — 1 schéma/base + 1 compte PostgreSQL par service ; lectures directes inter-services interdites ; migrations automatisées ; MongoDB préparé pour Delivery ; réinitialisation des données de démonstration scriptée ; sauvegarde minimale documentée.
- GF-1104 — inventaire des tests unitaires par service, tests d'intégration base/broker, tests de contrat, test end-to-end, test de charge ; chaque test placé dans la pipeline ; critères bloquants fixés.
- GF-1105 — SonarQube/SonarCloud analyse Java + C# + JS/TS ; Quality Gate défini ; **merge bloqué** si le gate échoue ; anomalies bloquantes traitées ; capture du score préparée.
- GF-1106 — scans dépendances + images Docker + secrets actifs en CI ; branches et PR protégées ; permissions GitHub Actions minimales ; aucun secret dans Git ; rôles Keycloak vérifiés ; actions sensibles journalisées ; scénario « secret détecté / scan en échec » prêt pour la soutenance.
- GF-1107 — depuis un environnement vierge : création des utilisateurs Keycloak, chargement du catalogue, passage d'une commande, paiement Mock validé, création + acceptation de la livraison, transmission des positions, livraison, clôture de la Saga vérifiée, email bonus vérifié si Notification Service actif. Exécutable en une commande et branché dans `cd.yml`.

### 7.15 EP-12 — Observabilité

- **Objectif** : métriques par stack, dashboards Grafana lisibles en soutenance, démonstration du scaling (HPA) et de la résilience.
- **Resp.** : D2/D3 (référent Prometheus/Grafana à désigner, §5.7) · **Dépend de** : EP-10, EP-02/EP-03.

| Clé | Type | Titre | Est. (j) | Dépend de | Sprint | Labels |
|---|---|---|---|---|---|---|
| GF-1201 | Story | Exposer les métriques de chaque stack | 2 | GF-203, GF-304 | 3 | infra |
| GF-1202 | Story | Déployer Prometheus + Grafana (`infra/monitoring`) | 1,5 | GF-1002 | 3 | infra |
| GF-1203 | Story | Construire les dashboards Grafana | 2 | GF-1201, GF-1202 | 3 | infra |
| GF-1204 | Story | Démontrer le scaling (HPA + test de charge) | 2 | GF-1005, GF-1203 | 4 | infra |
| GF-1205 | Task | Démontrer la résilience (kill pod, redelivery, idempotence) | 1 | GF-1204, GF-403 | 4 | infra |

**Critères d'acceptation**

- GF-1201 — chaque service expose ses métriques (latence, requêtes, erreurs) au format Prometheus ; scrape configuré.
- GF-1202 — Prometheus et Grafana déployés dans Minikube ; datasource Prometheus branchée ; accès documenté.
- GF-1203 — dashboards : requêtes/erreurs/latences, pods et leur consommation, métier (commandes, paiements, livraisons) ; un tableau de bord unique lisible pendant la soutenance.
- GF-1204 — Metrics Server installé ; cible = Catalog **ou** Order Service ; requests/limits CPU/mémoire définis ; HPA configuré ; script de charge sous `tests/performance/` ; passage d'un pod à plusieurs **puis** retour au minimum démontré ; captures conservées en secours.
- GF-1205 — redémarrage d'un pod en plein flux → reprise Kubernetes vérifiée ; redelivery RabbitMQ observée ; idempotence empêche le doublon ; limites du POC documentées.

### 7.16 EP-13 — Démonstration

- **Objectif** : scénarios répétés, dossier de preuves complet, soutenance chronométrée avec plan de secours.
- **Resp.** : Équipe.

| Clé | Type | Titre | Est. (j) | Dépend de | Sprint | Labels |
|---|---|---|---|---|---|---|
| GF-1301 | Story | Scénario nominal scripté et répété | 1,5 | GF-1107, GF-1204 | 4 | — |
| GF-1302 | Story | Scénarios d'échec scriptés et répétés | 1,5 | GF-1106, GF-1205 | 4 | — |
| GF-1303 | Task | Constituer le dossier de preuves | 1,5 | GF-1301, GF-1302 | 4 | — |
| GF-1304 | Task | Répétition générale de la soutenance | 1 | GF-1303 | 4 | — |

**Critères d'acceptation**

- GF-1301 — 11 étapes déroulées : pipeline lancée, architecture cible vs réelle, connexion client, commande, paiement réussi, récupération mobile, GPS, livraison, Saga terminée, Minikube/Grafana/pipeline verts, Mailjet si bonus disponible.
- GF-1302 — 4 scénarios rejouables : paiement refusé avec le Mock, pipeline bloquée par un test ou le Quality Gate, redémarrage d'un pod, redelivery RabbitMQ sans doublon.
- GF-1303 — captures Jira, historique Git + PR, résultats Sonar, résultats des scans, résultats de tests, dashboard Grafana, HPA avant/pendant/après, architecture cible et réelle, liste des écarts vs PowerPoint, axes d'amélioration, vidéo/captures de secours.
- GF-1304 — parole répartie, présentation chronométrée (majorité du temps sur la démo), toutes les machines et connexions testées, scénarios d'échec répétés, plan de secours prêt, questions techniques probables préparées.

### 7.17 Répartition par sprint (rappel)

| Sprint | Contenu backlog |
|---|---|
| Sprint 0 | EP-00 (tout), GF-101, GF-1001-1003, GF-1006, GF-1101-1103, GF-600, GF-800 |
| Sprint 1 | GF-201-203, GF-301-304, GF-501-502, GF-102-104, GF-701 (démarrage) |
| Sprint 2 | GF-401-404, GF-504-505, GF-601-602, GF-606, GF-105, GF-801 (démarrage) |
| Sprint 3 | GF-503, GF-603-604, GF-702, GF-802, GF-901-903, GF-1104-1106, GF-1201-1203 |
| Sprint 4 | GF-106, GF-1004-1005, GF-1107, GF-1204-1205, GF-1301-1304 |

### 7.18 Hors POC (label `hors-poc`)

À créer en Jira uniquement pour tracer la cible et les écarts (§4) : Customer Service, Restaurant Service, Local Assortment Service, Preparation Service, Complaint Service, Supplier Service, Reservation Service, Integration Hub, comptabilité, Redis, ELK, aide à la décision, migration du legacy, fournisseur cloud, HA multi-cluster.
