# GoodFood — Plan de réalisation

## 1. Lot attribué au développeur Spring Boot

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
- installation de RabbitMQ (D-06, §2.1), des bases de Catalog et d'Order, et de Redis (D-51) ;
- configuration du HPA et de Metrics Server ;
- gestion des secrets nécessaires à Keycloak, Mailjet et Stripe.

### Points d'intégration

- routes vers les cinq services obligatoires ;
- propagation du JWT ;
- routage WebSocket ou temps réel pour Delivery Service ;
- raccordement de Notification Service à RabbitMQ ;
- documentation de lancement et de démonstration.

## 2. Travail réparti entre les deux autres développeurs

Cette section constitue la base du backlog Jira. Qui prend quoi est décidé dans
le livret Scrum (§2.1).

Chaque tâche Jira doit contenir :

- une description et un objectif ;
- un responsable ;
- une estimation ;
- les dépendances ;
- des critères d'acceptation vérifiables ;
- un lien vers la Pull Request ;
- une preuve de validation : test, capture ou résultat de pipeline.

Le workflow Jira est celui du [livret Scrum](livret-scrum.md#21-workflow-jira)
(§2.1). Une tâche ne peut être placée dans `Terminé` que si elle respecte la
Definition of Done décrite plus bas.

### 2.1 Contraintes de répartition

La répartition est décidée dans le [livret Scrum](livret-scrum.md) (§5) : D-01
pour les services, D-03 pour le web et le mobile, D-06 pour RabbitMQ et ses
contrats, D-07 pour la supervision et le test de charge.

Elle couvre :

- Python (Django) ;
- ASP.NET Core/C# ;
- les cinq microservices obligatoires ;
- l'application web React ;
- l'application mobile du livreur (Capacitor et React, D-60) ;
- les travaux transverses qui ne sont pas déjà attribués au développeur Spring
  Boot.

La répartition doit garantir :

- au moins un microservice Python (Django) fonctionnel ;
- au moins un microservice ASP.NET Core fonctionnel ;
- la présence des deux stacks dans le parcours de commande démontré ;
- une charge de travail équilibrée ;
- une revue croisée entre développeurs ;
- aucun service connu d'une seule personne.

### 2.2 Catalog Service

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

### 2.3 Order Service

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

### 2.4 Saga Orchestrator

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

### 2.5 Payment Service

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

### 2.6 Delivery Service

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

### 2.7 Application web React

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

### 2.8 Application mobile livreur

#### Tâche : construire le parcours livreur minimal

Sous-tâches :

1. créer l'application (Capacitor et React, D-60) ;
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
