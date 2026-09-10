# GoodFood — Architecture retenue pour le POC

## 1. Objet

Ce document consolide le périmètre minimal du POC après analyse :

- du PowerPoint d'architecture initial ;
- des schémas C4 et de l'Option 3 ;
- des consignes écrites du Bloc 3 ;
- de la transcription de l'intervenant du 24 juillet ;
- des décisions prises par la nouvelle équipe de trois développeurs.

Il distingue :

- les composants indispensables au POC ;
- le bonus Mailjet ;
- le lot déjà attribué au développeur Spring Boot ;
- le travail restant à répartir entre les deux autres développeurs.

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

## 4. Composants techniques nécessaires

Ces composants ne sont pas comptés comme microservices métier :

| Composant | Rôle | Attribution |
|---|---|---|
| Spring Cloud Gateway | Routage, CORS, validation des JWT, corrélation des requêtes et routage WebSocket | Développeur Spring Boot |
| Keycloak | Gestion des utilisateurs, mots de passe, rôles et tokens OIDC/JWT | Développeur Spring Boot |
| RabbitMQ | Échanges asynchrones et commandes de la Saga | À répartir / responsabilité partagée |
| PostgreSQL | Données relationnelles isolées logiquement par service | À répartir / responsabilité partagée |
| MongoDB | Missions et historique des positions GPS | Avec Delivery Service |
| Minikube | Cluster Kubernetes local | Développeur Spring Boot |
| Helm | Installation reproductible dans Minikube | Développeur Spring Boot |
| GitHub Actions | Build, tests, scans, images et déploiement local | Développeur Spring Boot |
| Prometheus et Grafana | Métriques, dashboards et visualisation du scaling | À répartir |
| Metrics Server | Mesures nécessaires au HPA Minikube | Avec l'infrastructure Minikube |

## 5. Authentification

Il n'y aura pas de microservice Auth développé sur mesure.

La séparation retenue est :

- Keycloak gère les identités, mots de passe et rôles ;
- Spring Cloud Gateway valide les tokens JWT ;
- chaque microservice valide également le JWT pour éviter de faire confiance uniquement à la gateway ;
- le POC utilise au minimum les rôles `CUSTOMER`, `COURIER` et `ADMIN`.

Le développeur Spring Boot prend en charge :

- la configuration du realm Keycloak ;
- les utilisateurs et rôles de démonstration ;
- la sécurisation de Spring Cloud Gateway ;
- la transmission du JWT vers les microservices ;
- les règles d'accès aux routes client et livreur.

## 6. Parcours fonctionnel minimal

```text
1. Le client s'authentifie.
2. Le client consulte Catalog Service.
3. Le client compose un panier et crée une commande.
4. Order Service publie OrderPlaced.
5. Saga Orchestrator publie InitiatePayment.
6. Payment Service utilise Stripe Sandbox ou le Mock local.
7. Payment Service publie PaymentAuthorized ou PaymentFailed.
8. La Saga annule la commande en cas d'échec.
9. En cas de succès, la Saga publie CreateDelivery.
10. Delivery Service crée une mission.
11. L'application mobile livreur récupère la mission.
12. Le livreur consulte l'itinéraire et transmet sa position GPS.
13. Delivery Service enregistre les positions dans MongoDB.
14. Le client consulte l'état courant de la livraison.
15. Le livreur confirme la livraison.
16. Delivery Service publie DeliveryCompleted.
17. La Saga clôture la commande.
18. En bonus, Notification Service envoie un email Mailjet.
```

Le POC ne contient pas de Preparation Service. Le passage du paiement à la livraison est volontairement simplifié et devra être présenté comme une limitation du démonstrateur.

## 7. Saga minimale

La Saga utilise RabbitMQ et ne réalise aucun appel direct aux bases des autres services.

Événements et commandes indispensables :

```text
OrderPlaced
InitiatePayment
PaymentAuthorized
PaymentFailed
CreateDelivery
DeliveryCreated
DeliveryCompleted
CancelOrder
CompleteOrder
```

Compensations minimales :

| Échec | Action |
|---|---|
| Paiement refusé | Annuler la commande |
| Paiement indisponible | Réessayer un nombre limité de fois, puis annuler |
| Création de livraison impossible | Réessayer puis placer la Saga en intervention manuelle |

Tous les consommateurs doivent être idempotents. Les messages doivent contenir au minimum :

- `eventId` ;
- `eventType` ;
- `eventVersion` ;
- `correlationId` ;
- `orderId` ;
- `occurredAt`.

## 8. Suivi GPS minimal

Delivery Service doit :

- recevoir une position depuis l'application mobile ;
- stocker une position GeoJSON dans MongoDB ;
- conserver l'heure de collecte ;
- restituer la dernière position ;
- publier le changement de statut de la livraison ;
- diffuser ou rendre consultable la progression par le client.

L'itinéraire peut provenir d'un provider simulé. En revanche, la transmission et la restitution des positions doivent être fonctionnelles.

## 9. Interfaces indispensables

### Application web React

Fonctions minimales :

- connexion ;
- consultation du catalogue ;
- ajout au panier ;
- création de commande ;
- choix du provider de paiement de démonstration ;
- consultation du statut de commande ;
- consultation de la position ou du statut de livraison.

### Application mobile livreur

Fonctions minimales :

- connexion livreur ;
- liste des missions ;
- acceptation d'une mission ;
- affichage d'un itinéraire ;
- envoi ou simulation de positions GPS ;
- confirmation de récupération ;
- confirmation de livraison.

Une simple page responsive ne doit pas être considérée comme suffisante sans validation de l'intervenant. Une application React Native/Expo est recommandée.

## 10. Lot attribué au développeur Spring Boot

Le développeur Spring Boot prend en charge uniquement :

### Développement

- Spring Cloud Gateway ;
- intégration de l'authentification Keycloak ;
- Notification Service avec Mailjet, en bonus.

### Infrastructure et livraison

- Minikube ;
- charts Helm ;
- GitHub Actions ;
- déploiement automatisé dans Minikube ;
- configuration du HPA et de Metrics Server ;
- gestion des secrets nécessaires à Keycloak et Mailjet.

### Points d'intégration

- routes vers les cinq services obligatoires ;
- propagation du JWT ;
- routage WebSocket ou temps réel pour Delivery Service ;
- raccordement de Notification Service à RabbitMQ ;
- documentation de lancement et de démonstration.

## 11. Travail restant à répartir entre les deux autres développeurs

Cette section constitue la base du backlog Jira. Les responsables restent à
désigner, sauf pour le lot Spring Boot défini dans la section précédente.

Chaque tâche Jira doit contenir :

- une description et un objectif ;
- un responsable ;
- une estimation ;
- les dépendances ;
- des critères d'acceptation vérifiables ;
- un lien vers la Pull Request ;
- une preuve de validation : test, capture ou résultat de pipeline.

Le workflow Jira recommandé est :

```text
Backlog -> Ready -> In Progress -> In Review -> In Test -> Done
```

Une tâche ne peut être placée dans `Done` que si elle respecte la Definition of
Done décrite plus bas.

### 11.1 Contraintes de répartition

Les deux développeurs restants doivent se répartir :

- Jakarta EE ;
- ASP.NET Core/C# ;
- les cinq microservices obligatoires ;
- l'application web React ;
- l'application mobile React Native/Expo ;
- les travaux transverses qui ne sont pas déjà attribués au développeur Spring
  Boot.

La répartition doit garantir :

- au moins un microservice Jakarta EE fonctionnel ;
- au moins un microservice ASP.NET Core fonctionnel ;
- la présence des deux stacks dans le parcours de commande démontré ;
- une charge de travail équilibrée ;
- une revue croisée entre développeurs ;
- aucun service connu d'une seule personne.

### 11.2 Catalog Service

#### Tâche : définir le modèle minimal du catalogue

Description :

- définir les restaurants nécessaires à la démonstration ;
- définir les produits, menus, prix et disponibilités ;
- conserver des données simples et préchargées ;
- documenter que Restaurant Service et Local Assortment Service sont exclus du
  POC.

Sous-tâches :

1. créer les entités ou modèles `Restaurant`, `Product` et `MenuItem` ;
2. définir les identifiants et relations nécessaires ;
3. préparer un jeu de données de démonstration reproductible ;
4. créer les migrations PostgreSQL ;
5. vérifier que le catalogue permet de construire une commande complète.

Critères d'acceptation :

- au moins un restaurant et plusieurs produits sont disponibles ;
- les prix et disponibilités sont retournés par l'API ;
- les données sont recréées automatiquement dans un environnement vierge.

#### Tâche : exposer l'API Catalogue

Sous-tâches :

1. exposer `GET /restaurants` ;
2. exposer `GET /restaurants/{restaurantId}` ;
3. exposer `GET /restaurants/{restaurantId}/menu` ;
4. exposer un endpoint de santé ;
5. protéger les routes qui doivent nécessiter un JWT ;
6. documenter le contrat avec OpenAPI ;
7. produire des erreurs HTTP homogènes.

Critères d'acceptation :

- React peut afficher un restaurant et son menu ;
- les routes passent par Spring Cloud Gateway ;
- le contrat OpenAPI est versionné dans le monorepo.

#### Tâche : tester et conteneuriser Catalog Service

Sous-tâches :

1. tests unitaires des règles de disponibilité ;
2. tests d'intégration API/PostgreSQL ;
3. test de validation du JWT ;
4. création du Dockerfile ;
5. ajout des probes de santé ;
6. exposition des métriques ;
7. intégration au chart Helm et à GitHub Actions.

### 11.3 Order Service

#### Tâche : définir la commande minimale

Description :

- gérer le panier transmis par React ;
- créer une commande ;
- conserver le snapshot des produits et prix ;
- suivre le statut global de la commande.

Sous-tâches :

1. créer les modèles `Order`, `OrderItem` et `OrderStatus` ;
2. définir les statuts `PENDING_PAYMENT`, `PAID`, `DELIVERY_PENDING`,
   `IN_DELIVERY`, `DELIVERED` et `CANCELLED` ;
3. enregistrer le prix et le libellé des produits au moment de la commande ;
4. créer les migrations PostgreSQL ;
5. garantir qu'une commande ne peut pas être vide ;
6. calculer et vérifier le montant total.

#### Tâche : exposer l'API Commande

Sous-tâches :

1. exposer `POST /orders` ;
2. exposer `GET /orders/{orderId}` ;
3. exposer `GET /customers/{customerId}/orders` si nécessaire au frontend ;
4. vérifier l'identité du client à partir du JWT ;
5. empêcher un client de consulter la commande d'un autre client ;
6. documenter l'API avec OpenAPI.

Critères d'acceptation :

- une commande est créée depuis React ;
- elle possède un identifiant stable ;
- son statut peut être consulté pendant toute la démonstration.

#### Tâche : intégrer Order Service à RabbitMQ

Sous-tâches :

1. publier `OrderPlaced` ;
2. consommer `CancelOrder` ;
3. consommer `CompleteOrder` ;
4. rendre les consommateurs idempotents ;
5. propager `correlationId` et `orderId` ;
6. gérer les messages non traitables ;
7. tester les doublons et redeliveries.

#### Tâche : tester et conteneuriser Order Service

Sous-tâches :

1. tests unitaires du calcul de commande ;
2. tests d'intégration PostgreSQL ;
3. tests d'intégration RabbitMQ ;
4. tests d'autorisation ;
5. Dockerfile, probes et métriques ;
6. intégration Helm et GitHub Actions.

### 11.4 Saga Orchestrator

#### Tâche : modéliser la machine d'état

Sous-tâches :

1. définir les états de la Saga ;
2. utiliser `orderId` comme identifiant de corrélation ;
3. persister l'état de chaque Saga dans PostgreSQL ;
4. définir les transitions nominales ;
5. définir les transitions d'échec ;
6. documenter la machine d'état dans un diagramme.

Flux nominal minimal :

```text
OrderPlaced
-> InitiatePayment
-> PaymentAuthorized
-> CreateDelivery
-> DeliveryCreated
-> DeliveryCompleted
-> CompleteOrder
```

#### Tâche : implémenter les compensations

Sous-tâches :

1. traiter `PaymentFailed` ;
2. publier `CancelOrder` en cas de refus définitif ;
3. limiter le nombre de retries ;
4. gérer l'échec de création d'une livraison ;
5. prévoir un état `MANUAL_INTERVENTION` ;
6. journaliser les transitions et raisons d'échec.

Critères d'acceptation :

- le scénario nominal termine la commande ;
- le scénario de paiement refusé annule la commande ;
- une redelivery RabbitMQ ne déclenche pas deux paiements ou deux livraisons.

#### Tâche : fiabiliser et tester la Saga

Sous-tâches :

1. mécanisme d'idempotence ;
2. persistance de l'état ;
3. tests de transitions ;
4. test de reprise après redémarrage ;
5. test d'un événement reçu en double ;
6. Dockerfile, probes, métriques, Helm et pipeline.

### 11.5 Payment Service

#### Tâche : définir l'abstraction de paiement

Sous-tâches :

1. créer l'interface `PaymentProvider` ;
2. définir une réponse commune succès/refus/erreur ;
3. ne jamais enregistrer de numéro de carte ;
4. enregistrer uniquement les références techniques, montants et statuts ;
5. créer les migrations PostgreSQL.

#### Tâche : implémenter MockPaymentProvider

Sous-tâches :

1. scénario de succès déterministe ;
2. scénario de refus déterministe ;
3. scénario de timeout ou indisponibilité ;
4. sélection du provider par configuration ;
5. tests sans dépendance Internet.

Critères d'acceptation :

- le parcours complet fonctionne sans Stripe ;
- les scénarios succès et échec sont reproductibles.

#### Tâche : implémenter StripePaymentProvider

Sous-tâches :

1. utiliser uniquement Stripe Sandbox/Test ;
2. injecter les clés via un Secret ;
3. créer la demande de paiement ;
4. vérifier le statut du paiement ;
5. vérifier la signature des webhooks si des webhooks sont utilisés ;
6. empêcher le double paiement par clé d'idempotence ;
7. prévoir un repli rapide vers le provider Mock.

#### Tâche : intégrer Payment Service à la Saga

Sous-tâches :

1. consommer `InitiatePayment` ;
2. publier `PaymentAuthorized` ;
3. publier `PaymentFailed` ;
4. conserver le lien avec `orderId` et `correlationId` ;
5. gérer les retries sans doubler le paiement ;
6. tester les deux providers.

#### Tâche : conteneuriser et superviser Payment Service

Sous-tâches :

1. Dockerfile ;
2. probes de santé ;
3. métriques succès/refus/latence ;
4. logs sans donnée sensible ;
5. Helm et GitHub Actions ;
6. tests unitaires et d'intégration.

### 11.6 Delivery Service

#### Tâche : gérer les missions de livraison

Sous-tâches :

1. créer une mission à partir de `CreateDelivery` ;
2. gérer les statuts `AVAILABLE`, `ACCEPTED`, `PICKED_UP`, `IN_TRANSIT` et
   `DELIVERED` ;
3. exposer les missions disponibles au livreur ;
4. permettre au livreur d'accepter une mission ;
5. empêcher deux livreurs d'accepter la même mission ;
6. publier `DeliveryCreated` et `DeliveryCompleted`.

#### Tâche : implémenter le suivi GPS MongoDB

Sous-tâches :

1. définir les collections de livraison et de positions ;
2. enregistrer les positions au format GeoJSON ;
3. créer un index géospatial `2dsphere` ;
4. conserver l'heure et le livreur associés à chaque position ;
5. exposer la dernière position ;
6. protéger l'envoi des positions par le rôle `COURIER` ;
7. empêcher un livreur de modifier une autre mission.

Critères d'acceptation :

- une position envoyée par le mobile apparaît dans MongoDB ;
- le client peut obtenir la dernière position ;
- plusieurs positions successives forment un historique.

#### Tâche : proposer un suivi temps réel

Sous-tâches :

1. choisir la technologie WebSocket, SSE ou polling ;
2. documenter le choix ;
3. raccorder le flux à Spring Cloud Gateway ;
4. diffuser la dernière position au frontend client ;
5. prévoir un fallback par polling ;
6. tester une reconnexion.

#### Tâche : fournir un itinéraire de démonstration

Sous-tâches :

1. définir une route simulée ;
2. fournir la liste ordonnée des coordonnées ;
3. afficher le point de départ, la destination et le trajet ;
4. faire progresser la position le long du trajet ;
5. fonctionner sans fournisseur cartographique externe si nécessaire.

#### Tâche : tester et conteneuriser Delivery Service

Sous-tâches :

1. tests du cycle de vie d'une mission ;
2. test de concurrence lors de l'acceptation ;
3. tests MongoDB et index géospatial ;
4. test du flux RabbitMQ ;
5. test de sécurité livreur ;
6. Dockerfile, probes, métriques, Helm et pipeline.

### 11.7 Application web React

#### Tâche : construire le parcours client minimal

Sous-tâches :

1. écran de connexion ;
2. récupération et conservation sécurisée du token ;
3. liste des restaurants ;
4. affichage du menu ;
5. panier local ;
6. récapitulatif et validation ;
7. création de la commande ;
8. sélection Stripe Sandbox ou Mock si ce choix est exposé ;
9. affichage du statut de commande ;
10. affichage du statut ou de la position de livraison ;
11. gestion des erreurs et chargements.

Critères d'acceptation :

- un utilisateur peut passer une commande sans appel manuel à l'API ;
- le statut final `DELIVERED` est visible ;
- les routes protégées nécessitent une authentification.

#### Tâche : tester et livrer le frontend web

Sous-tâches :

1. tests des composants critiques ;
2. test du parcours de commande ;
3. vérifications d'accessibilité de base ;
4. Dockerfile ;
5. configuration par environnement ;
6. déploiement Helm ;
7. intégration GitHub Actions.

### 11.8 Application mobile livreur

#### Tâche : construire le parcours livreur minimal

Sous-tâches :

1. créer l'application React Native/Expo ;
2. écran de connexion livreur ;
3. liste des missions disponibles ;
4. détail d'une mission ;
5. acceptation d'une mission ;
6. bouton de récupération de la commande ;
7. affichage de l'itinéraire ;
8. émission réelle ou simulée des positions GPS ;
9. affichage de la progression ;
10. bouton de confirmation de livraison ;
11. gestion de la perte de connexion.

Critères d'acceptation :

- le livreur récupère une commande créée depuis React Web ;
- une mission ne peut être acceptée qu'une fois ;
- le déplacement est visible côté client ;
- le livreur peut clôturer la livraison.

#### Tâche : tester et préparer la démonstration mobile

Sous-tâches :

1. test sur émulateur ou appareil physique ;
2. validation du GPS simulé ;
3. validation de l'authentification ;
4. validation des changements de statut ;
5. préparation d'un appareil ou émulateur de secours ;
6. documentation du lancement.

### 11.9 Messaging, contrats et données

#### Tâche : définir les contrats RabbitMQ

Sous-tâches :

1. nommer les exchanges et routing keys ;
2. définir les événements dans AsyncAPI ;
3. définir les schémas JSON versionnés ;
4. imposer `eventId`, `eventType`, `eventVersion`, `correlationId`, `orderId`
   et `occurredAt` ;
5. définir les politiques de retry ;
6. définir les dead-letter queues ;
7. créer des exemples de messages ;
8. tester la compatibilité Jakarta EE/.NET/Spring.

#### Tâche : organiser les données

Sous-tâches :

1. créer une base ou un schéma PostgreSQL par service ;
2. créer un compte distinct par service ;
3. interdire les lectures directes entre services ;
4. automatiser les migrations ;
5. préparer MongoDB pour Delivery Service ;
6. définir la réinitialisation des données de démonstration ;
7. documenter la sauvegarde minimale.

#### Tâche : réaliser le test de parcours complet

Sous-tâches :

1. démarrer un environnement vierge ;
2. créer les utilisateurs Keycloak ;
3. charger le catalogue ;
4. passer une commande ;
5. valider le paiement Mock ;
6. créer et accepter la livraison ;
7. transmettre les positions ;
8. livrer la commande ;
9. vérifier la clôture de la Saga ;
10. vérifier l'email bonus si Notification Service est actif.

### 11.10 Qualité, sécurité et tests

#### Tâche : définir la stratégie de tests

Sous-tâches :

1. identifier les tests unitaires par service ;
2. identifier les tests d'intégration base/broker ;
3. définir les tests de contrat ;
4. définir le test end-to-end ;
5. définir le test de charge ;
6. placer chaque test dans la pipeline ;
7. fixer les critères bloquants.

#### Tâche : mettre en place la qualité du code

Sous-tâches :

1. configurer SonarQube ou SonarCloud ;
2. analyser Java, C# et JavaScript/TypeScript ;
3. définir un Quality Gate ;
4. bloquer le merge si le Quality Gate échoue ;
5. traiter les anomalies bloquantes ;
6. préparer une capture ou démonstration du score.

#### Tâche : appliquer la politique de sécurité

Sous-tâches :

1. scanner les dépendances ;
2. scanner les images Docker ;
3. scanner les secrets ;
4. protéger les branches et Pull Requests ;
5. limiter les permissions GitHub Actions ;
6. ne stocker aucun secret dans Git ;
7. vérifier les rôles Keycloak ;
8. journaliser les actions sensibles ;
9. préparer un scénario de secret détecté ou de scan en échec.

### 11.11 Observabilité, charge et résilience

#### Tâche : créer les dashboards

Sous-tâches :

1. exposer les métriques de chaque stack ;
2. configurer Prometheus ;
3. configurer Grafana ;
4. afficher les requêtes, erreurs et latences ;
5. afficher les pods et leur consommation ;
6. afficher les commandes, paiements et livraisons ;
7. préparer un dashboard lisible pendant la soutenance.

#### Tâche : démontrer le scaling

Sous-tâches :

1. installer Metrics Server ;
2. choisir Catalog Service ou Order Service comme cible ;
3. définir les requests/limits CPU et mémoire ;
4. configurer le HPA ;
5. préparer le script de charge ;
6. montrer le passage d'un pod à plusieurs pods ;
7. montrer le retour au nombre minimal ;
8. conserver les captures en solution de secours.

#### Tâche : démontrer la résilience

Sous-tâches :

1. redémarrer un pod pendant un flux ;
2. vérifier la reprise Kubernetes ;
3. vérifier la redelivery RabbitMQ ;
4. vérifier que l'idempotence empêche un doublon ;
5. documenter les limites du POC.

### 11.12 Gestion du projet dans Jira

#### Tâche : créer et configurer le projet Jira

Sous-tâches :

1. créer le projet GoodFood ;
2. créer les types `Epic`, `Story`, `Task`, `Bug` et `Spike` ;
3. configurer le workflow ;
4. créer les versions ou jalons ;
5. créer les composants par service et par application ;
6. donner accès aux trois développeurs ;
7. définir les labels de stack : `spring`, `jakarta`, `dotnet`, `react`,
   `mobile` et `infra`.

Livrable :

- board Jira utilisable et visible pendant la soutenance.

#### Tâche : structurer le backlog Jira

Les Epics minimales sont :

| Epic | Contenu | Attribution |
|---|---|---|
| EP-00 Pilotage et Scrum | Organisation, sprints, risques et REX | À désigner |
| EP-01 Gateway et Auth | Spring Cloud Gateway et Keycloak | Développeur Spring Boot |
| EP-02 Catalog | Catalogue minimal | À répartir |
| EP-03 Order | Commande et statuts | À répartir |
| EP-04 Saga | Orchestration et compensations | À répartir |
| EP-05 Payment | Stripe Sandbox et Mock | À répartir |
| EP-06 Delivery | Mission, GPS, MongoDB et temps réel | À répartir |
| EP-07 Web Client | Parcours de commande React | À répartir |
| EP-08 Mobile Livreur | Mission, itinéraire et livraison | À répartir |
| EP-09 Notification bonus | RabbitMQ et Mailjet | Développeur Spring Boot |
| EP-10 Plateforme | Minikube, Helm et GitHub Actions | Développeur Spring Boot |
| EP-11 Qualité et sécurité | Sonar, tests et scans | Responsabilité partagée |
| EP-12 Observabilité | Prometheus, Grafana, HPA et charge | À répartir |
| EP-13 Démonstration | Scénarios, support et répétition | Responsabilité partagée |

Sous-tâches :

1. transformer chaque section technique de ce document en Story ou Task ;
2. ajouter des critères d'acceptation ;
3. relier les dépendances ;
4. estimer les éléments ;
5. prioriser les éléments indispensables avant les bonus ;
6. placer Mailjet après validation du parcours obligatoire ;
7. identifier clairement les tâches hors POC.

#### Tâche : désigner les rôles Scrum

Rôles à répartir :

- Product Owner : tient les priorités, clarifie les besoins et accepte les
  stories ;
- Scrum Master : anime les cérémonies, suit les obstacles et maintient le
  livret Scrum ;
- référent technique : maintient la cohérence des contrats et décisions ;
- référent qualité/sécurité : suit Sonar et les scans.

Une personne peut tenir plusieurs rôles, mais les responsabilités doivent être
écrites et visibles.

### 11.13 Suivi Scrum

#### Tâche : définir la Definition of Ready

Une Story est `Ready` si :

- sa description est comprise ;
- ses critères d'acceptation sont écrits ;
- ses dépendances sont identifiées ;
- son contrat API ou événement est suffisamment défini ;
- elle est estimée ;
- un responsable peut la prendre sans nouvelle décision bloquante.

#### Tâche : définir la Definition of Done

Une Story est `Done` si :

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

#### Tâche : organiser les sprints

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

#### Tâche : tenir le Daily et le suivi des obstacles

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

#### Tâche : maintenir le livret Scrum

Le livret doit contenir :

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

### 11.14 Traçabilité Git et Pull Requests

#### Tâche : relier Jira et Git

Sous-tâches :

1. utiliser la clé Jira dans les branches et commits ;
2. lier chaque Pull Request à sa Story ;
3. utiliser des branches courtes ;
4. protéger `main` ;
5. imposer au moins une revue ;
6. imposer la réussite des contrôles CI ;
7. utiliser le squash merge ;
8. conserver un historique permettant de démontrer la participation de chacun.

Exemples :

```text
feature/GF-23-order-create
fix/GF-41-delivery-position
GF-23: create minimal order endpoint
```

### 11.15 Risques et arbitrages

#### Tâche : maintenir le registre des risques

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

### 11.16 Préparation de la soutenance

#### Tâche : préparer les scénarios de démonstration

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
10. montrer Minikube, Grafana et la pipeline réussie ;
11. montrer Mailjet si le bonus est disponible.

Scénarios d'échec :

1. paiement refusé avec le Mock ;
2. pipeline bloquée par un test ou un Quality Gate ;
3. redémarrage d'un pod ;
4. éventuelle redelivery RabbitMQ sans doublon.

#### Tâche : préparer les preuves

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

#### Tâche : répéter la soutenance

Sous-tâches :

1. répartir la parole ;
2. chronométrer la présentation ;
3. réserver la majorité du temps à la démonstration ;
4. tester toutes les machines et connexions ;
5. répéter les scénarios d'échec ;
6. préparer un plan de secours ;
7. noter les questions techniques probables ;
8. corriger les points faibles après chaque répétition.

## 12. Éléments exclus du POC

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

## 13. Organisation du repository

Le projet utilise un monorepo organisé par service et non par langage.

Chaque service possède son propre code, son fichier de build, son Dockerfile,
ses migrations et ses tests. La technologie utilisée est documentée dans le
`README.md` du service et dans le backlog Jira, mais elle ne détermine pas
l'arborescence.

```text
apps/
├── customer-web/
└── courier-mobile/

gateway/
└── spring-cloud-gateway/

services/
├── catalog-service/
├── order-service/
├── saga-orchestrator/
├── payment-service/
├── delivery-service/
└── notification-service/

apis/
├── openapi/
├── asyncapi/
└── events/

infra/
├── helm/
├── keycloak/
├── minikube/
└── monitoring/

tests/
├── integration/
├── end-to-end/
└── performance/

.github/
└── workflows/
```

La structure interne minimale de chaque service est :

```text
service-name/
├── src/
├── tests/
├── migrations/
├── Dockerfile
├── README.md
└── fichier de build propre à la technologie
```

Les noms des services restent stables même si leur technologie change. Cette
organisation évite que l'architecture métier dépende du langage et permet de
comprendre immédiatement les responsabilités du système.

## 14. Points restant à décider en équipe

1. Répartition des cinq services obligatoires entre les deux développeurs.
2. Choix du runtime Jakarta EE.
3. Répartition des applications React Web et React Native.
4. Technologie temps réel de Delivery Service.
5. Provider d'itinéraire simulé.
6. Responsable de RabbitMQ et des contrats AsyncAPI.
7. Responsable de Prometheus/Grafana et du test de charge.
8. Organisation de la deuxième solution CI/CD demandée dans la consigne écrite.

## 15. Point de vigilance

Mailjet est un bonus métier, mais Notification Service ne doit pas être la seule preuve fragile de la présence de Spring Boot.

Pour sécuriser la démonstration des trois technologies :

- Spring Cloud Gateway doit être présenté comme une application Spring Boot exécutée dans Minikube ;
- Notification Service doit être démarré et consommer au moins un événement ;
- au moins un service Jakarta EE et un service ASP.NET Core doivent participer au parcours principal.

La consigne écrite demande également deux solutions CI/CD. GitHub Actions est la solution retenue pour GoodFood, mais une seconde solution reste à définir ou à faire valider comme non nécessaire par l'intervenant.
