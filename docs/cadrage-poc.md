# GoodFood — Cadrage du POC

## 1. Objet

Ce document consolide le périmètre minimal du POC après analyse :

- du PowerPoint d'architecture initial ;
- des schémas C4 et de l'Option 3 ;
- des consignes écrites du Bloc 3 ;
- de la transcription de l'intervenant du 24 juillet ;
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
