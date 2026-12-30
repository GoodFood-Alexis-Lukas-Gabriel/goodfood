# GoodFood — Architecture technique

## 1. Composants techniques nécessaires

Ces composants ne sont pas comptés comme microservices métier :

| Composant | Rôle | Attribution |
|---|---|---|
| Spring Cloud Gateway | Routage, CORS, validation des JWT, corrélation des requêtes et routage du flux temps réel (SSE, [livret](livret-scrum.md), D-04). Seule porte d'entrée : elle sert aussi le site client, à la même adresse que l'API (D-57) | Développeur Spring Boot |
| Keycloak | Gestion des utilisateurs, mots de passe, rôles et tokens OIDC/JWT | Développeur Spring Boot |
| RabbitMQ | Échanges asynchrones et commandes de la Saga | Contrats : Alexis ; installation : développeur Spring Boot ([livret](livret-scrum.md), D-06) |
| PostgreSQL | Données relationnelles isolées logiquement par service | Installation, avec les bases de Catalog et d'Order : développeur Spring Boot (GF-65) ; remise à zéro et sauvegarde : Alexis (GF-72) |
| MongoDB | Missions et historique des positions GPS | Installation, avec Delivery Service : Lukas (GF-55) ; remise à zéro et sauvegarde : Alexis (GF-72) |
| Redis | Cache de Catalog, vide à chaque démarrage | Installation : développeur Spring Boot (GF-105) ; code du cache : Alexis (GF-106). [Livret](livret-scrum.md), D-51 et D-54 |
| Minikube | Cluster Kubernetes local | Développeur Spring Boot |
| Helm | Installation reproductible dans Minikube | Développeur Spring Boot |
| GitHub Actions | Build, tests, scans, images et déploiement local | Développeur Spring Boot |
| Prometheus et Grafana | Métriques, alertes et visualisation du scaling, dans un seul tableau de bord ([`infra/monitoring/`](../infra/monitoring/README.md)) | Développeur Spring Boot ([livret](livret-scrum.md), D-07) |
| Metrics Server | Mesures nécessaires au HPA Minikube | Avec l'infrastructure Minikube |

## 2. Authentification

Il n'y aura pas de microservice Auth développé sur mesure.

La séparation retenue est :

- Keycloak gère les identités, mots de passe et rôles ;
- Spring Cloud Gateway valide les tokens JWT ;
- chaque microservice valide également le JWT pour éviter de faire confiance uniquement à la gateway ;
- la gateway ne vérifie un rôle que pour les missions du livreur, `COURIER` ; tout autre contrôle de rôle ou de propriétaire se fait dans le service (décision D-43 du [livret](livret-scrum.md)) ;
- une seule route d'API se passe de JWT, `POST /webhooks/stripe` de Payment Service, publique à l'adresse `POST /payments/webhooks/stripe` : Stripe n'en envoie pas. La gateway la laisse passer, et Payment refuse un webhook sans signature valide, ou signé depuis plus de 5 minutes. Le secret qui vérifie la signature (`whsec_…`) vient d'un Secret Kubernetes, lu quand Stripe est activé ; sans lui, Payment refuse tous les webhooks (décision du 18/12, [APP-17](test-strategy.md)) ;
- le POC utilise au minimum les rôles `CUSTOMER`, `COURIER` et `ADMIN`.

Le développeur Spring Boot prend en charge :

- la configuration du realm Keycloak ;
- les utilisateurs et rôles de démonstration ;
- la sécurisation de Spring Cloud Gateway ;
- la transmission du JWT vers les microservices ;
- les règles d'accès aux routes client et livreur.

## 3. Parcours fonctionnel minimal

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
```

En bonus, Notification Service envoie un e-mail par Mailjet quand la commande est créée (étape 4), annulée (étape 8) ou livrée (étape 16). Pour l'instant, celui de l'annulation ne se déclenche pas : Order ne la publie pas encore (D-26).

Le POC ne contient pas de Preparation Service. Le passage du paiement à la livraison est volontairement simplifié et devra être présenté comme une limitation du démonstrateur.

## 4. Saga minimale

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

## 5. Suivi GPS minimal

Delivery Service doit :

- recevoir une position depuis l'application mobile ;
- stocker une position GeoJSON dans MongoDB ;
- conserver l'heure de collecte ;
- restituer la dernière position ;
- publier le changement de statut de la livraison ;
- diffuser ou rendre consultable la progression par le client.

L'itinéraire peut provenir d'un provider simulé. En revanche, la transmission et la restitution des positions doivent être fonctionnelles.

## 6. Interfaces indispensables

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

Une simple page responsive ne doit pas être considérée comme suffisante sans validation de l'intervenant. L'application est donc installée sur le téléphone : une appli Android, faite avec Capacitor et React ([livret Scrum](livret-scrum.md), D-60). Ce choix reste à faire valider par l'intervenant.

## 7. Organisation du repository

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
├── data/
├── helm/
├── jenkins/
├── keycloak/
├── minikube/
├── monitoring/
├── helm-release.sh
└── startup-checks.sh

tests/
├── comparisons/
├── integration/
├── end-to-end/
├── performance/
├── resilience/
└── demo-orders.sh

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
