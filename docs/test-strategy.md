# Stratégie de tests du POC GoodFood

Ce document répond à la tâche « définir la stratégie de tests » de
[Intégration, qualité et exploitation](qualite-exploitation.md#2-qualité-sécurité-et-tests)
(ticket GF-73). Il dit quels risques on teste, avec quel type de test, à quel
moment de la [chaîne CI/CD](ci-cd.md), et ce qu'on choisit de ne pas tester.

Principe retenu : **aucune erreur n'est acceptée sur les parcours critiques**
(commande, paiement, livraison), sur les règles métier ni sur la sécurité. On
allège seulement ailleurs, là où un bug reste léger et se corrige vite (§9).

## 1. Contexte et périmètre

- Une franchise de 150 restaurants fait 80 % de son chiffre en ligne : une
  commande perdue, un double débit, une fuite de données ou une panne au pic du
  midi coûtent de l'argent et des appels au support.
- Le POC couvre Catalog, Order, Saga, Payment et Delivery, l'application web et
  l'application mobile du livreur ([cadrage](cadrage-poc.md)). Notification est un
  bonus.
- Trois langages, une base par service, RabbitMQ entre les services, Keycloak
  pour les identités, Stripe en mode Test et un Mock déterministe pour le
  paiement, Minikube et Helm ([architecture](architecture-technique.md)).
- Équipe de 3 développeurs, rendu le 8 janvier 2027.

## 2. Attributs de qualité visés (ISO/IEC 25010:2023)

Priorité 1 : une défaillance coûte de l'argent ou la confiance des clients.
Priorité 2 : elle dégrade le service sans perte directe. Priorité 3 : elle
ralentit l'équipe.

| Attribut | Ce qu'il veut dire pour GoodFood | Pourquoi ici | Priorité | Risques (§3) |
|---|---|---|---|---|
| Fiabilité | Une commande payée va toujours jusqu'au bout, une seule fois, même après une panne | 80 % du chiffre passe en ligne : une commande perdue ou payée deux fois, c'est de l'argent rendu et un appel au support | 1 | APP-1, APP-3, APP-4, APP-8, APP-11 à APP-16, ISOL-4, ISOL-5, DEV-5, OBS-4 |
| Sécurité | Chacun ne voit que ce qui est à lui, et rien ne fuit, du code au cluster | Paiements, adresses et positions des livreurs : une fuite touche des clients de trois pays | 1 | APP-2, APP-17, catégories 3.2 à 3.5 |
| Adéquation fonctionnelle | Le client paie le bon montant, pour des articles disponibles | Un prix faux ou un plat indisponible se rembourse à la main, restaurant par restaurant | 1 | APP-2, APP-5, APP-7 |
| Efficacité de performance | Le pic du midi passe sans erreur, en ajoutant des pods | L'appli actuelle ne tient pas les pics : c'est la raison de la refonte | 2 | APP-6 |
| Compatibilité | Les services, écrits en trois langages, se comprennent | Un format mal lu casse la Saga sans erreur visible | 2 | APP-9, APP-15 |
| Capacité d'interaction | On peut commander au clavier ou avec un lecteur d'écran, et le livreur travaille même avec un réseau faible | Le client commande seul en ligne ; le livreur est dehors, sur réseau mobile | 2 | APP-10, APP-16, AUTH-6 |
| Maintenabilité | Le code, les tests et la supervision restent sains | Trois développeurs, cinq services, trois langages : un défaut doit se trouver vite | 3 | Analyse statique et Quality Gate, OBS-1 à OBS-3 |
| Flexibilité | Le système se déploie sur un environnement vierge et se met à jour | Le POC est rejoué sur Minikube à chaque démonstration | 3 | Déploiement Helm, DEV-5 |
| Sûreté | Sans objet : le POC ne commande aucun appareil physique | — | — | — |

## 3. Risques et tests, par catégorie

Cotes : probabilité × impact, de 1 à 3 chacun. Ce sont des estimations de
l'équipe, pas des mesures. Chaque risque est coté en risque brut, comme si aucun test
ni contrôle n'existait ; les choix de conception (par exemple le `.gitignore` ou
la capture à l'acceptation du livreur) comptent, sauf le mécanisme que le
test vérifie (pour APP-1, la clé d'idempotence ne baisse pas la cote). Les
protections que les frameworks donnent d'office, sans code à nous (gestion
d'erreur, nouvelles tentatives), comptent aussi. Le risque résiduel se mesure
quand les tests existent, à la revue des cotes du §8 (échelle et méthode
retenues le 17/12). La probabilité des risques du produit (APP, AUTH, ISOL,
RES, OBS) se juge sur l'application en service, au rythme de 150 restaurants ;
celle des risques de développement (DEV), sur la durée du projet. Chaque cote
est justifiée, avec un cas, en
[annexe](#annexe--justification-des-cotes) :

| Cote | Probabilité | Impact |
|---|---|---|
| 1 | Rare : il faut un concours de circonstances inhabituel | Gêne visible, vite corrigée, sans argent ni donnée en jeu |
| 2 | Possible : arrivera quelques fois (une panne, une erreur de code plausible) | Une commande ou un utilisateur touché, réparable à la main, sans débit à tort ni fuite |
| 3 | Fréquent : presque sûr chaque jour au pic, ou dès le premier mois | Argent pris à tort ou perdu, fuite de données, ou parcours en panne pour tous au pic |
 « Vraie dépendance » veut dire : la base ou le broker
réels, lancés en conteneur pendant le test. Les étages sont décrits au §7.

### 3.1 Applicatif

**Commande et argent**

| # | Risque | P×I | Tests | Étage |
|---|---|---|---|---|
| APP-1 | Double commande ou double paiement : double clic, nouvelle tentative après un timeout, message relivré | 3×3 | Unitaire : clé d'idempotence. Intégration, vraie base et vrai RabbitMQ : la même requête envoyée deux fois en même temps donne une commande ; le même message rejoué N fois donne un paiement | PR |
| APP-2 | Commande sur un prix ou une disponibilité périmés (page non rafraîchie), ou prix modifié dans le navigateur | 3×2 | Catalog valide la commande dans la Saga avant le paiement (choix du 16/12, voir §10). Unitaire : prix changé, article indisponible, prix envoyé différent du catalogue, donc refus. Intégration : la Saga annule sur un refus, sans paiement ; si Catalog ne répond pas, annulation après un nombre d'essais borné | PR |
| APP-4 | Refus, timeout ou capture du paiement mal traités | 3×3 | Le paiement est seulement autorisé à la commande, puis prélevé (capturé) quand un livreur accepte la mission (choix du 17/12, voir §10). Unitaire : classement de chaque réponse. Un timeout n'est lu ni comme un succès ni comme un refus : après un nombre d'essais borné avec la même clé d'idempotence, Payment relit le statut. Autorisé : la commande continue. Non autorisé : l'autorisation éventuelle est annulée, puis la commande, et le client est prévenu que rien n'a été débité. Statut toujours inconnu : l'annulation est réessayée, puis `MANUAL_INTERVENTION` avec alerte (OBS-1). Capture refusée ou sans réponse : essais bornés, puis `MANUAL_INTERVENTION` avec alerte. Intégration avec le Mock, qui imite l'autorisation, la capture et l'annulation : succès, refus, timeout avant et après l'autorisation, échec de la capture ; aucun cas ne prélève le client sans livreur | PR |
| APP-5 | Montant faux, commande vide, règle de disponibilité fausse | 2×2 | Unitaire pur, valeurs limites : 0 et 1 article, quantité négative, prix à 0, calcul du total, prix et libellé figés à la commande | PR |
| APP-17 | Stripe en mode Test ne se comporte pas comme le Mock : webhook mal signé accepté, webhook reçu deux fois ou dans le désordre, statut mal relu après un timeout | 2×3 | Intégration contre Stripe en mode Test, clé de test injectée par un secret : un webhook mal signé est refusé ; le même webhook reçu deux fois ne change l'état qu'une fois ; après un timeout, la relecture du statut donne la bonne réponse ; une autorisation se capture une fois, et une autorisation annulée ne se capture plus. Les mêmes cas tournent contre le Mock et contre Stripe, et doivent donner le même résultat : c'est ce qui prouve que le Mock remplace bien Stripe | Après déploiement |

**Saga et livraison**

| # | Risque | P×I | Tests | Étage |
|---|---|---|---|---|
| APP-3 | Commande payée perdue ou bloquée dans la Saga : pod redémarré, message acquitté avant l'écriture, compensation qui échoue | 2×3 | Unitaire : chaque transition de la machine d'états, valide et invalide. Intégration : arrêt du consommateur avant puis après l'écriture, relivraison sans doublon. Après déploiement : pod de la Saga tué au milieu d'une commande, qui finit dans un état connu | PR, après déploiement |
| APP-8 | Deux livreurs acceptent la même course | 2×2 | Intégration avec une vraie MongoDB : N acceptations simultanées donnent un succès et des refus clairs ; une mission qui n'est plus `AVAILABLE` ne s'accepte pas. Un test instable se corrige, il ne sort pas du blocage | PR |
| APP-11 | Repas jamais livré, client débité ou montant bloqué : création de la livraison impossible, ou aucun livreur n'accepte la mission dans le délai prévu | 2×3 | Intégration : la création de livraison échoue à chaque essai, puis la Saga passe en `MANUAL_INTERVENTION` ([architecture](architecture-technique.md), §4) et une alerte part (OBS-1) ; rien n'a été prélevé, puisque la capture attend l'acceptation d'un livreur (APP-4). Une mission restée `AVAILABLE` au-delà du délai : l'autorisation est annulée, puis la commande, et le client est prévenu. Après déploiement : Delivery arrêté pendant une commande, la commande finit dans cet état et l'alerte se voit sur le tableau de bord | PR, après déploiement |
| APP-12 | Événement jamais envoyé : la base est écrite, puis le pod meurt avant la publication sur RabbitMQ | 2×3 | Chaque service écrit l'événement dans sa base, dans la même transaction que la donnée, puis un relais le publie (_transactional outbox_, voir §10). Intégration : RabbitMQ coupé juste après l'écriture, l'événement part à son retour, et le consommateur ne le traite qu'une fois. Après déploiement : pod d'Order tué juste après la création d'une commande | PR, après déploiement |
| APP-13 | Message qui échoue toujours : il bloque la file, ou il est perdu | 1×1 | Intégration : un message qui fait échouer le consommateur à chaque fois est essayé N fois, puis mis dans la file des messages non traitables ; les messages suivants passent ; une fois la cause corrigée, il est rejoué depuis cette file, sans doublon. Un message dans cette file déclenche une alerte (OBS-1) | PR |
| APP-14 | Une étape de la Saga attend une réponse qui ne vient jamais (Payment ou Delivery muet) | 2×3 | Unitaire : chaque étape a un délai ; une fois dépassé, la Saga suit la transition prévue (nouvel essai, compensation ou `MANUAL_INTERVENTION`). Intégration : Payment puis Delivery ne répondent plus, aucune commande ne reste dans un état intermédiaire au-delà du délai | PR |
| APP-15 | Messages reçus dans le désordre ou très en retard : livraison créée après une annulation, position GPS plus ancienne que la dernière | 2×2 | Unitaire : un événement qui ne correspond plus à l'état courant est ignoré et tracé, sans faire reculer l'état ; une position plus ancienne que la dernière n'écrase pas celle-ci. Intégration : les mêmes messages envoyés dans l'ordre inverse donnent le même état final | PR |

**Parcours, charge et usage**

| # | Risque | P×I | Tests | Étage |
|---|---|---|---|---|
| APP-6 | Pic de charge : erreurs ou latence trop haute, pas de passage à plusieurs pods | 3×2 | Charge sur Minikube avec le Mock : aucune commande en erreur et aucun double paiement sous charge (bloquant) ; latence suivie, seuil fixé après une première mesure ; démonstration du HPA | Après déploiement ; charge complète à la demande |
| APP-7 | Parcours complet cassé alors que chaque service est vert | 2×3 | Bout en bout sur Minikube : parcours nominal (commande, paiement, livraison, clôture) et parcours d'échec critiques (paiement refusé, article devenu indisponible, double clic sur « Valider »). Parcours de commande sur les moteurs de Chrome et de Safari. Côté livreur, le même parcours passe par l'appli mobile, sur un émulateur : connexion, acceptation, récupération, positions, confirmation de livraison | Après déploiement |
| APP-10 | Un client ne peut pas commander au clavier ou avec un lecteur d'écran | 2×2 | Contrôle automatique de l'accessibilité des composants et des pages du parcours de commande (critère de GF-57) | PR |
| APP-16 | Le livreur perd le réseau pendant une livraison : confirmation perdue, ou envoyée deux fois au retour du réseau | 3×2 | Unitaire, appli mobile : les actions faites hors réseau sont gardées puis envoyées au retour, chacune avec sa clé d'idempotence. Intégration : la même confirmation reçue deux fois donne un seul `DeliveryCompleted`. Bout en bout : réseau de l'émulateur coupé puis rétabli pendant la livraison, la livraison se clôture une seule fois | PR, après déploiement |

**Échanges entre services**

| # | Risque | P×I | Tests | Étage |
|---|---|---|---|---|
| APP-9 | Un format de message change et casse un autre service | 2×2 | Contrat : chaque message produit et consommé est validé contre son schéma versionné dans `apis/` ; une version inconnue va dans la file des messages non traitables | PR |

### 3.2 Authentification et autorisation

| # | Risque | P×I | Tests | Étage |
|---|---|---|---|---|
| AUTH-1 | Un appel passe sans identité valide : jeton absent, expiré ou mal signé, service appelé directement sans passer par la gateway | 2×3 | Intégration par service, avec des JWT de test : chaque cas répond 401 | PR |
| AUTH-2 | Un utilisateur agit sur ce qui ne lui appartient pas : commande d'un autre client, mission d'un autre livreur, action d'un autre rôle | 2×2 | Intégration par service, avec des JWT de test de chaque rôle (`CUSTOMER`, `COURIER`, `ADMIN`) : chaque cas répond 403 | PR |
| AUTH-3 | Un compte créé par inscription reçoit un rôle de trop | 1×3 | Après déploiement : un compte inscrit n'a que `CUSTOMER` ; `COURIER` et `ADMIN` ne s'obtiennent pas seuls | Après déploiement |
| AUTH-4 | Un jeton ou une donnée sensible écrits dans les logs | 2×2 | Intégration : les logs d'une requête authentifiée ne contiennent ni l'en-tête `Authorization` ni le jeton | PR |
| AUTH-5 | Le suivi en temps réel montre la livraison d'un autre client, ou reste ouvert avec un jeton expiré | 1×2 | Intégration, à travers la gateway : une connexion sans jeton est refusée ; le client A ne reçoit aucune position de la commande du client B ; à l'expiration du jeton, la connexion se ferme. Coupure de la connexion : le client se reconnecte, ou passe au repli prévu (relecture régulière du statut) | PR |
| AUTH-6 | Le jeton expire côté web ou mobile, en pleine commande ou en pleine livraison | 2×1 | Unitaire, web et mobile : sur un 401, le jeton est renouvelé puis la requête rejouée une seule fois ; si le renouvellement échoue, retour à la connexion sans perdre le panier ni l'action en cours du livreur. Bout en bout : Keycloak de test réglé avec une durée de jeton courte, le parcours de commande et celui du livreur vont jusqu'au bout | PR, après déploiement |

### 3.3 Isolation des services

| # | Risque | P×I | Tests | Étage |
|---|---|---|---|---|
| ISOL-1 | Un service compromis ou mal réglé se sert des accès d'un autre : il lit ou modifie sa base, ou publie et lit ses messages (par exemple un faux `PaymentAuthorized` publié depuis un autre pod que Payment) | 1×1 | Après déploiement : le compte de base de chaque service est refusé sur les bases des autres (un compte par service, §1 de [qualite-exploitation](qualite-exploitation.md)) ; le compte RabbitMQ de chaque service est refusé sur les échanges et les files des autres | Après déploiement |
| ISOL-3 | Un service reçoit les secrets d'un autre (par exemple la clé Stripe hors de Payment) | 2×2 | Contrôle du rendu des charts Helm : chaque pod ne monte que ses propres secrets | PR |
| ISOL-4 | Un service en panne ou surchargé entraîne les autres | 2×2 | Contrôle des charts : chaque pod a des limites de processeur et de mémoire. Après déploiement : Notification arrêtée, les commandes continuent | PR, après déploiement |
| ISOL-5 | Keycloak, une base ou la gateway tombent | 2×3 | Après déploiement. Keycloak arrêté : les jetons déjà émis restent acceptés jusqu'à leur expiration (clés de signature gardées en cache), une nouvelle connexion est refusée avec un message clair, aucune commande en cours n'est perdue. Base d'Order arrêtée : Order répond 503 et sort du trafic par sa sonde, les autres services continuent, les messages attendent dans RabbitMQ et sont traités au retour. Un pod de la gateway tué : l'autre réplica répond (deux réplicas au moins, voir §10) | Après déploiement |

### 3.4 Réseau

| # | Risque | P×I | Tests | Étage |
|---|---|---|---|---|
| RES-1 | Un service, une base ou une console d'administration (RabbitMQ, Keycloak) joignable depuis l'extérieur du cluster | 1×3 | Après déploiement : depuis l'extérieur, seule la gateway répond ; tout le reste refuse la connexion | Après déploiement |
| RES-2 | CORS ouvert à toutes les origines | 2×2 | Intégration : une requête venant d'une origine inconnue est refusée | PR |
| RES-3 | Un pod joint un pod qui ne le concerne pas | 2×2 | Filtrage réseau entre pods (refus par défaut, puis seules les liaisons prévues). Après déploiement : un pod de Catalog ne joint pas la base d'Order. Minikube doit être démarré avec un plugin réseau qui applique ce filtrage (voir §10) | Après déploiement |
| RES-4 | Faille web classique sur la gateway (en-têtes de sécurité manquants, injection) | 2×2 | Scan dynamique de base de la gateway ; une alerte haute bloque | Après déploiement |

### 3.5 Développement et livraison

| # | Risque | P×I | Tests | Étage |
|---|---|---|---|---|
| DEV-1 | Un secret ou un fichier `.env` commité | 2×3 | Recherche de secrets avant le commit (hook, pour le confort, contournable) et dans la CI sur tout l'historique (la vraie barrière). En cas de fuite : le secret est changé (GF-67) | Avant le commit, PR |
| DEV-2 | Une dépendance ou une image vulnérable | 3×2 | Scan des dépendances et de la configuration (échec sur les failles critiques et hautes), scan de chaque image après sa construction, mises à jour de Dependabot | PR, après déploiement, chaque semaine |
| DEV-3 | Une action de CI tierce modifiée par son auteur | 1×3 | Chaque action est épinglée par son empreinte (SHA) ; un contrôle en PR le vérifie | PR |
| DEV-4 | Réglages du dépôt affaiblis : permissions des workflows trop larges, branche `main` ou `dev` non protégée, `ci-gate` non obligatoire | 2×2 | Contrôle des réglages par l'API GitHub ; un écart ouvre une alerte | Chaque semaine |
| DEV-5 | Une mise à jour casse un environnement existant (migration de base) | 2×2 | Après déploiement : mise à jour depuis la version précédente, sur une base qui contient déjà ses données, en plus du déploiement sur un Minikube vierge | Après déploiement |

### 3.6 Exploitation

| # | Risque | P×I | Tests | Étage |
|---|---|---|---|---|
| OBS-1 | Un incident passe inaperçu : commande en `MANUAL_INTERVENTION`, message dans la file des messages non traitables, échecs de paiement en hausse | 1×2 | Après déploiement : chaque cas, provoqué volontairement (APP-11, APP-13, refus en série du Mock), déclenche son alerte et se voit sur le tableau de bord | Après déploiement |
| OBS-2 | Un pod malade reçoit encore du trafic, ou les métriques manquent pendant la démonstration | 2×2 | Contrôle des charts : chaque pod a ses sondes de vie et de disponibilité. Après déploiement : chaque service expose ses métriques, et un service dont la base est coupée passe « non prêt » (ISOL-5) | PR, après déploiement |
| OBS-3 | Impossible de suivre une commande d'un service à l'autre | 2×2 | Intégration : le `correlationId` reçu par la gateway ou dans un message se retrouve dans les logs et dans chaque message émis. Bout en bout : une commande se retrouve dans les logs de tous les services avec le même `correlationId` | PR, après déploiement |
| OBS-4 | Une sauvegarde existe mais ne se restaure pas | 1×3 | Restauration des bases d'Order et de Delivery sur un environnement vierge : la commande et sa livraison sont retrouvées | Chaque semaine |

Les règles elles-mêmes (gestion des secrets, protection des branches,
permissions) sont dans la politique de sécurité (GF-75) et la gestion des
secrets (GF-67). Ce document dit seulement quel test attrape quel risque, et
quand.

**En plus, sur tous les services** : analyse statique et Quality Gate
(maintenabilité).

## 4. Forme : tester chaque service avec ses vraies dépendances

Le POC est fait de microservices : la plupart des défauts graves vivent entre le
code et ses dépendances (concurrence, contrainte en base, idempotence, message
relivré, droits d'un compte). Ils ne se voient qu'avec la vraie base, le vrai
broker et le vrai cluster. Le poids des tests porte donc sur l'intégration de
chaque service, entourée de tests unitaires sur les règles métier, de
contrôles après le déploiement pour l'isolation et le réseau, et d'un petit
nombre de tests de bout en bout sur les parcours critiques.

| Niveau | Ce qu'il prouve | Risques |
|---|---|---|
| Unitaire | Une règle métier, sans base ni réseau ; le comportement hors réseau et le renouvellement du jeton côté web et mobile | APP-1 à APP-5, APP-14 à APP-16, AUTH-6 |
| Intégration | Un service avec sa base et RabbitMQ en conteneur | APP-1 à APP-4, APP-8, APP-11 à APP-16, AUTH-1, AUTH-2, AUTH-4, AUTH-5, RES-2, OBS-3 |
| Contrat | Un message conforme à son schéma, des deux côtés ; le Mock conforme à Stripe | APP-9, APP-17 |
| Contrôle de configuration | Charts, workflows et réglages conformes | ISOL-3, ISOL-4, DEV-2 à DEV-4, OBS-2 |
| Après déploiement | Isolation, exposition, droits, mise à jour, alertes et métriques sur le cluster | AUTH-3, ISOL-1, ISOL-4, RES-1, RES-3, RES-4, DEV-5, APP-17, OBS-1, OBS-2 |
| Bout en bout | Le parcours entier, sur le cluster déployé, côté client et côté livreur | APP-7, APP-16, AUTH-6, OBS-3 |
| Charge | Pas d'erreur sous le pic, passage à plusieurs pods | APP-6 |
| Résilience | Reprise après une panne provoquée | APP-3, APP-11, APP-12, ISOL-4, ISOL-5, §7 |
| Restauration | Une sauvegarde se relit | OBS-4 |

## 5. Doublures et environnements

- **Paiement** : le Mock déterministe en CI et en charge (succès, refus,
  timeout, sans Internet) ; Stripe en mode Test pour la démonstration. Après le
  déploiement, les mêmes cas tournent contre Stripe en mode Test (APP-17), pour
  prouver que le Mock lui ressemble. Stripe en production n'est pas testé (§9).
- **Base et broker** : jamais simulés dans les tests d'intégration, toujours en
  conteneur.
- **Identités** : des JWT de test signés pour chaque rôle, jamais de vrai jeton.
  Après le déploiement, le vrai Keycloak du cluster émet les jetons.
- **Appli mobile** : un émulateur pour le bout en bout, avec une coupure du
  réseau provoquée (APP-16).
- **Après déploiement, bout en bout, charge et pannes** : Minikube vierge,
  déployé par Helm, avec un plugin réseau qui applique le filtrage entre pods.

## 6. Données de test

- Catalogue préchargé (GF-34) et utilisateurs de test par rôle, recréés à
  chaque environnement vierge.
- Chaque test d'intégration crée ses propres données : aucun test ne dépend de
  l'ordre des autres.
- Aucune vraie carte (cartes de test du mode Test seulement), aucun secret ni
  jeton dans Git ni dans les logs.

## 7. Place dans la CI/CD

```mermaid
flowchart LR
  K[Commit] --> H[Recherche de secrets<br/>avant le commit]
  H --> PR[Pull Request]
  PR --> U[Unitaires]
  PR --> I[Intégration, contrats,<br/>auth, CORS, logs]
  PR --> A[Accessibilité]
  PR --> S[Scans, configuration,<br/>Quality Gate]
  U & I & A & S --> G{ci-gate}
  G -->|vert| F[Fusion]
  F --> D[Déploiement<br/>Minikube]
  D --> X[Isolation, exposition,<br/>droits, mise à jour,<br/>Stripe mode Test]
  X --> E[Bout en bout<br/>web et mobile]
  E --> P[Pannes provoquées<br/>et alertes]
  P --> L[Charge réduite]
  N[Chaque nuit] --> M[Mutation]
  W[Chaque semaine] --> R[Scans, réglages<br/>du dépôt, restauration]
```

| Étage | Contenu | Déclencheur | Bloque | Durée cible |
|---|---|---|---|---|
| Avant le commit | Recherche de secrets, clé du ticket dans le message (DEV-1) | Hook local | Le commit, mais contournable : la CI refait le contrôle | Quelques secondes |
| PR | Unitaires, intégration, contrats, authentification, CORS, logs, accessibilité, scans, contrôle des charts et des workflows, Quality Gate | `ci.yml`, `security.yml`, à chaque PR | La fusion (`ci-gate`) | Unitaires < 2 min, intégration < 5 min (piste du cours, à confirmer par mesure) |
| Après déploiement | Isolation, exposition, rôles, mise à jour (DEV-5), Stripe en mode Test (APP-17), scan dynamique, bout en bout web et mobile, pannes provoquées et leurs alertes, charge réduite sans erreur | `cd.yml` | La livraison | À mesurer |
| Chaque nuit | Mutation sur les règles métier critiques (Order, Saga, Payment, règle de prix de Catalog) | À créer | Rien : le score est suivi (§8) | — |
| Chaque semaine | Scans complets, réglages du dépôt (DEV-2, DEV-4), restauration des sauvegardes (OBS-4) | `security.yml` (planifié), contrôle des réglages et restauration à créer | Rien : un écart ouvre une alerte | — |
| À la demande | Charge complète et démonstration du HPA ; démonstration d'une chaîne bloquée | Manuel, dont `demo-failure.yml` | Rien | — |

**Pannes provoquées après le déploiement** : un pod de la Saga tué, un pod
d'Order tué juste après une création (APP-12), RabbitMQ arrêté puis relancé,
Payment qui répond lentement, Delivery arrêté (APP-11), Keycloak arrêté, la base
d'Order arrêtée, un pod de la gateway tué (ISOL-5), Notification arrêtée. Après
chaque panne, chaque commande finit dans un état connu (livrée, annulée ou
`MANUAL_INTERVENTION`), sans double paiement, et chaque commande en
`MANUAL_INTERVENTION` a déclenché son alerte (OBS-1).

**Critères bloquants** : un test des étages PR et après déploiement qui échoue
bloque ; aucun test n'est désactivé pour obtenir une chaîne verte ; un test
instable se corrige en priorité, il ne passe pas en non bloquant.

## 8. Indicateurs, preuves et amélioration continue

### Indicateurs suivis

- Taux de tests instables (objectif : aucun sur les parcours critiques).
- Durée de chaque étage.
- Score de mutation des règles métier critiques : suivi ; seuil fixé après une
  première mesure.
- Défauts trouvés après la fusion, et failles ouvertes par gravité.
- Commandes en `MANUAL_INTERVENTION` et messages non traitables à la fin de
  chaque test après déploiement (objectif : aucun qui n'ait été provoqué).
- Couverture : suivie, ce n'est pas une cible.

### Preuves produites

| Étage | Preuve | Où elle est gardée |
|---|---|---|
| PR | Rapports des tests unitaires, d'intégration et de contrat ; résultat du Quality Gate ; résultats des scans | Joints au run de la CI ; Quality Gate sur SonarQube Cloud |
| Après déploiement | Rapport du bout en bout (capture ou vidéo de chaque échec) ; état final de chaque commande après chaque panne provoquée ; alertes reçues | Joints au run de `cd.yml` |
| Charge et HPA | Rapport de charge ; nombre de pods avant, pendant et après le pic ; tableau de bord | Joints au run, captures gardées pour la soutenance |
| Chaîne bloquée | Un run rouge pour chaque scénario de `demo-failure.yml` : test qui échoue, Quality Gate, dépendance vulnérable, secret détecté, déploiement raté | Historique des runs |
| Chaque nuit, chaque semaine | Score de mutation ; résultat de la restauration et du contrôle des réglages | Joints au run |

Avant la soutenance, les preuves finales sont copiées avec les autres preuves
du projet ([pilotage et soutenance](pilotage-soutenance.md)), avec des captures
de secours.

### Critères d'acceptation et tests

Chaque critère d'acceptation d'une Story est prouvé par au moins un test
automatique, dont le nom reprend le critère. La PR de la Story liste les
critères et les risques du §3 qu'elle couvre, avec le test qui prouve chacun :
la DoD le vérifie.

### Amélioration continue

- Un défaut trouvé après la fusion : on écrit d'abord le test qui le reproduit
  et qui échoue, puis la correction. S'il montre un risque absent du §3, celui-ci
  y entre avec sa cote.
- Une anomalie bloquante de Sonar ou d'un scan se traite avant la fusion, pas
  après.
- À chaque rétrospective de sprint, l'équipe relit les indicateurs et revoit les
  cotes P×I ; les changements sont notés dans le [livret Scrum](livret-scrum.md).

### Deuxième solution CI/CD

Quelle que soit la seconde solution retenue ([CI/CD](ci-cd.md), « Points
ouverts »), elle lance les mêmes tests de l'étage PR. La comparaison porte donc
sur une même suite : durée, résultat identique, lisibilité d'un échec.

## 9. Ce qu'on ne teste pas, ou qu'on teste moins, et pourquoi

Rien ici ne touche un parcours critique, une règle métier ni une protection de
§3.2 à §3.6.

| Allègement | Pourquoi | Ce qui ferait y revenir |
|---|---|---|
| Pas de test unitaire dédié pour la plomberie sans logique (objets de transfert, conversions, configuration) | Les tests d'intégration la traversent ; une erreur s'y voit tout de suite | Une conversion qui porte une règle |
| Écrans hors parcours critique (accueil, profil, historique) et affichage de la carte dans l'appli livreur : tests de composant seulement | Un défaut y est visible et sans perte d'argent ; le parcours du livreur lui-même est testé de bout en bout (APP-7, APP-16) | Un écran qui entre dans un parcours critique |
| Un seul moteur de navigateur hors parcours de commande | Le parcours de commande est déjà testé sur deux moteurs (APP-7) | Un défaut propre à un navigateur signalé |
| Pas de seuil de couverture bloquant, pas d'obligation d'un test par classe, mutation limitée aux règles critiques | Ces conventions ralentissent sans protéger d'un risque de §3 | Un défaut échappé dans du code non testé |
| Notification (bonus) : test unitaire du contenu, pas de test avec Mailjet | Un e-mail perdu ne bloque pas la commande (ISOL-4 le vérifie) | Notification qui entre dans le périmètre |
| Pas de contrats écrits par les consommateurs, seulement la validation par schéma des deux côtés (APP-9) | Une seule équipe tient tous les services : le schéma commun suffit | Un consommateur extérieur à l'équipe |
| Trafic non chiffré entre les pods | Le cluster tourne sur un poste local ; l'entrée par la gateway reste le seul point exposé (RES-1) | Un déploiement hors poste local |
| Pas de test d'intrusion complet, seulement le scan dynamique de base (RES-4) | Les risques de §3.2 à §3.4 sont déjà testés un par un | Une mise en production |
| Textes des messages d'erreur et mise en page | Fragiles, ils ne protègent aucune règle métier | — |
| Latence non bloquante tant qu'il n'y a pas de mesure de départ (APP-6) | Un seuil inventé ne prouve rien | La première mesure sur Minikube |
| Stripe en production : aucun test avec un compte réel | Le mode Test de Stripe suffit pour le POC et il est testé (APP-17) ; un test court avec le compte réel suffira au passage en production (risque accepté le 17/12) | Passage en production |
| Litiges, remboursements hors Saga | Hors du périmètre du POC ([cadrage](cadrage-poc.md)) | Passage en production |

## 10. Écarts avec l'existant et points ouverts

- **APP-2** : la validation par Catalog dans la Saga est un choix du 16/12, à
  confirmer en équipe. Elle ajoute une étape au [flux de
  l'architecture](architecture-technique.md) (§3), deux messages dans `apis/`,
  et touche GF-36 (Catalog) et GF-37 (Order).
- **APP-4** : choix du 17/12, à confirmer en équipe. Le paiement est autorisé
  à la commande et capturé quand un livreur accepte la mission. Un timeout suit
  l'[architecture](architecture-technique.md) (§4 : « réessayer un nombre
  limité de fois, puis annuler »), après une relecture du statut et l'annulation
  de l'autorisation. Le flux du §3 de l'architecture gagne une étape de capture,
  qui touche Payment et la Saga. Stripe rend le montant bloqué quand on annule
  une autorisation (note `docs/recherches/stripe-sandbox.md`).
- **Exigences ajoutées par cette stratégie**, à faire valider en équipe, car
  elles changent la conception :
  - APP-11 : un délai d'acceptation des missions ; une fois dépassé,
    l'autorisation et la commande sont annulées ;
  - APP-12 : la _transactional outbox_ dans chaque service qui publie ;
  - APP-14 : un délai par étape de la Saga ;
  - ISOL-1 : un compte RabbitMQ par service ;
    [qualite-exploitation](qualite-exploitation.md) (§1) ne le prévoit que pour
    PostgreSQL ;
  - ISOL-5 : au moins deux réplicas de la gateway ;
  - OBS-1 : des alertes, que la conception ne prévoit pas encore ;
  - APP-17 : une clé Stripe de test dans les secrets de la CI, pour l'étage
    après déploiement.
- **RES-3** : `cd.yml` démarre Minikube sans choisir de plugin réseau. Or le
  plugin par défaut de Minikube n'applique aucun filtrage entre pods (doc de
  Minikube, page *Network Policy*) : il faut le démarrer avec Calico ou un
  équivalent.
- **DEV-3** : les actions sont épinglées par version, et `cd.yml` utilise même
  `medyagh/setup-minikube@latest`, qui suit la dernière version publiée.
- `ci.yml` ne reconnaît pas encore les modules Python/Django (GF-87) : leurs
  tests ne tourneraient pas.
- `cd.yml` ne se lance que sur un push vers `main` : tout l'étage après
  déploiement ne passe qu'après la fusion dans `main`, pas sur `dev`.
- Aucun workflow de nuit (mutation) ni de contrôle des réglages du dépôt
  n'existe.
- `tests/integration`, `tests/end-to-end` et `tests/performance` ne contiennent
  encore qu'un README, et aucun service n'a de code : aucun test de ce document
  n'existe encore.

## Annexe : justification des cotes

Chaque cote suit l'échelle du §3 (risque brut). Revue faite risque par risque
le 17/12, du score le plus haut au plus bas.

**APP-1, double commande ou double paiement : 3×3**
- Cas : au pic du midi, un client clique deux fois sur « Valider », ou son
  navigateur renvoie la requête après un timeout ; RabbitMQ livre deux fois le
  même `InitiatePayment`.
- Probabilité 3 : le double clic arrive chaque jour sur 150 restaurants, et
  RabbitMQ livre un message « au moins une fois » : un doublon est son
  fonctionnement normal, pas une panne.
- Impact 3 : deux commandes ou deux débits pour un repas, de l'argent pris à
  tort et remboursé par le support.

**APP-4, refus, timeout ou capture du paiement mal traités : 3×3**
- Cas : la carte de la cliente est refusée (plafond atteint), Stripe répond trop
  tard, ou la capture échoue quand le livreur accepte.
- Probabilité 3 : un timeout est rare, mais un refus de carte arrive plusieurs
  fois par jour sur 150 restaurants. Le classement des réponses est le mécanisme
  testé : il ne baisse pas la cote.
- Impact 3 : une commande lancée sans paiement (argent perdu pour le
  restaurant), ou une cliente débitée pour une commande annulée.

**APP-2, prix ou disponibilité périmés : 3×2**
- Cas : une cliente remplit son panier à 12 h 05 ; à 12 h 10 le restaurant
  marque le tiramisu épuisé ; elle valide à 12 h 12 sans rafraîchir. Variante :
  le prix est modifié dans le navigateur.
- Probabilité 3 : un plat épuisé pendant le rush, sur 150 restaurants, arrive
  presque chaque jour. La validation par Catalog est le mécanisme testé.
- Impact 2 : une commande touchée, un plat à rembourser à la main ou un appel à
  la cliente. La variante du prix modifié vaudrait 2×3, même score.

**APP-11, repas jamais livré, client débité ou montant bloqué : 2×3**
- Cas : un vendredi midi, aucun livreur n'accepte la mission dans le délai, ou
  Delivery n'arrive pas à créer la mission.
- Probabilité 2 : un manque de livreurs peut arriver, sans être fréquent.
- Impact 3 : la capture à l'acceptation protège la cliente si elle marche, mais
  c'est le mécanisme testé : sans test, une capture trop tôt ou une autorisation
  jamais annulée prend ou bloque l'argent sans repas.

**DEV-1, secret ou fichier `.env` commité : 2×3**
- Cas : un développeur colle la clé Mailjet dans `values.yaml` pour un essai,
  puis commite et pousse.
- Probabilité 2 : le `.gitignore` exclut `*.env` (choix de conception, compté),
  mais pas `.env.local` ni une clé collée dans un fichier de configuration ou un
  test. Peut arriver une ou deux fois pendant le projet.
- Impact 3 : le mot de passe admin de Keycloak ouvre tous les comptes, une clé
  Mailjet envoie de vrais e-mails au nom de GoodFood. Un secret poussé est
  considéré comme fuité.

**APP-3, commande payée perdue ou bloquée dans la Saga : 2×3**
- Cas : le pod de la Saga redémarre (déploiement, manque de mémoire) pendant une
  commande ; le message était acquitté, l'état pas encore écrit : la commande
  reste « paiement en cours ».
- Probabilité 2 : un pod redémarre de temps en temps, et le volume du pic rend
  plus probable qu'il tombe au milieu d'un traitement ; ce n'est pas pour autant
  chaque jour.
- Impact 3 : une commande payée qui n'avance plus, cliente débitée ou argent
  bloqué, sans repas.

**APP-7, parcours complet cassé alors que chaque service est vert : 2×3**
- Cas : Order et Payment passent leurs tests, mais la gateway envoie `/orders`
  vers un mauvais port, ou Order publie `orderId` quand la Saga attend
  `order_id` : plus aucune commande n'aboutit.
- Probabilité 2 : cinq services en trois langages, écrits par trois personnes,
  rendent une casse possible à chaque mise à jour ; en service, elle arrivera
  quelques fois, sans être quotidienne (de même sur le mois de réalisation).
- Impact 3 : quand le parcours casse, il casse pour tous les clients au pic.

**APP-12, événement jamais envoyé : 2×3**
- Cas : Payment enregistre en base que la carte est autorisée ; juste avant
  l'envoi de `PaymentAuthorized`, le pod meurt ou la connexion à RabbitMQ coupe
  une seconde : la Saga n'apprend jamais que c'est payé.
- Probabilité 2 : la fenêtre entre l'écriture et l'envoi est très courte, mais
  sur des milliers de commandes au pic, une coupure finira par y tomber quelques
  fois, sans être quotidienne. L'outbox est le mécanisme testé.
- Impact 3 : montant bloqué, commande qui attend sans fin, et rien ne le
  signale : la panne est silencieuse.

**APP-13, message qui échoue toujours : 1×1**
- Cas : Order envoie une date dans un format que Delivery refuse (les deux ne
  sont pas forcément écrits dans le même langage), ou Catalog publie une
  version 2 d'un message avant que Delivery sache la lire : le consommateur
  échoue à chaque essai.
- Probabilité 1 : les adresses et les données sont en français et contrôlées à
  la saisie, et les frameworks donnent d'office une gestion d'erreur et des
  nouvelles tentatives.
- Impact 1 : choix de l'équipe, pour la même raison. Écart noté : si la file
  se bloquait, l'échelle donnerait 3 (plus aucune livraison créée au pic). Le
  test reste, car les règles du POC imposent des nouvelles tentatives bornées
  et une file des messages non traitables.

**APP-14, étape de la Saga sans réponse : 2×3**
- Cas : la Saga envoie `CreateDelivery`, mais Delivery est arrêté (déploiement
  raté, MongoDB indisponible) : aucune réponse ne revient, et la commande déjà
  autorisée reste « livraison en préparation » sans limite de temps.
- Probabilité 2 : un service muet arrive quelques fois en service (panne, mise à
  jour ratée), sans être quotidien. Aucun framework ne fixe d'office un délai à
  une étape de Saga : c'est le mécanisme testé.
- Impact 3 : montant bloqué et pas de repas ; si Delivery tombe, toutes les
  commandes du moment restent bloquées.

**APP-17, Stripe en mode Test ne se comporte pas comme le Mock : 2×3**
- Cas : Stripe envoie deux fois le même webhook pour une commande, alors que le
  Mock ne le fait jamais, et Payment publie deux `PaymentAuthorized` ; ou le
  code n'appelle pas la vérification de signature et un faux webhook
  « autorisé » est accepté.
- Probabilité 2 : la doc Stripe dit qu'un même événement arrive
  « occasionally » plus d'une fois (note `docs/recherches/stripe-sandbox.md`) :
  quelques fois sur les paiements du service, sans être quotidien. La
  bibliothèque Stripe fournit la vérification de signature, mais elle ne
  s'applique que si notre code l'appelle : pas de protection d'office.
- Impact 3 : un faux webhook accepté valide une commande non payée (argent
  perdu) ; un doublon mal géré fait avancer la Saga deux fois sur le paiement.

**AUTH-1, appel sans identité valide : 2×3**
- Cas : un service ajoute une vue `GET /deliveries/{id}` sans permission ; un
  appel sans jeton, ou venu d'un autre pod sans passer par la gateway, reçoit
  l'adresse et le téléphone d'une cliente.
- Probabilité 2 : la bibliothèque de validation refuse d'office un JWT expiré ou
  mal signé, mais une route oubliée reste possible avec cinq services écrits par
  trois personnes. Cette cote dépend beaucoup du framework : Django REST
  Framework laisse une vue ouverte par défaut (`AllowAny`, note
  `docs/recherches/test-strategy.md`) ; un framework qui refuse tout par défaut
  ferait plutôt descendre la probabilité à 1. À revoir quand la répartition des
  services entre technologies sera décidée.
- Impact 3 : fuite de données personnelles, ou commande modifiée par n'importe
  qui.

**AUTH-2, action sur ce qui appartient à un autre : 2×2**
- Cas : Léa, connectée en `CUSTOMER`, remplace `/orders/1042` par `/orders/1043`
  dans l'URL et voit la commande de Marc ; ou un livreur marque « livrée » la
  mission d'un collègue.
- Probabilité 2 : aucun framework ne vérifie d'office que la ressource
  appartient à l'utilisateur du jeton : c'est notre code, dans chaque route qui
  prend un identifiant. Il faut qu'un utilisateur essaie un autre numéro :
  quelques fois en service, sans être quotidien.
- Impact 2 : choix de l'équipe. Une seule commande est touchée ; au pire, elle
  est annulée par un autre client : gênant, mais vite réglé à la main.
  Écart noté : l'échelle met une fuite de données en 3, et les données d'un
  seul client vues par un autre en restent une. Le test reste, car les règles
  du POC imposent que chaque service vérifie le rôle et l'accès à la ressource.

**AUTH-3, rôle de trop à l'inscription : 1×3**
- Cas : pour un essai de l'appli mobile, quelqu'un ajoute `COURIER` aux rôles
  par défaut du realm et oublie de l'enlever : chaque client inscrit voit toutes
  les missions, avec l'adresse des clients.
- Probabilité 1 : Keycloak ne donne d'office à un compte inscrit que les rôles
  par défaut du realm (`default-roles-<realm>`, note
  `docs/recherches/test-strategy.md`) ; il faut une erreur de réglage du realm,
  pas un oubli dans notre code.
- Impact 3 : tous les comptes inscrits pendant l'erreur ont accès aux adresses
  de toutes les missions, ou aux actions d'administration avec `ADMIN`.

**AUTH-5, suivi en temps réel d'une autre livraison, ou resté ouvert : 1×2**
- Cas : Léa change l'identifiant de commande dans l'abonnement du canal temps
  réel et voit le livreur de Marc approcher de chez lui ; ou son jeton expire
  pendant le suivi et la connexion reste ouverte.
- Probabilité 1 : la gateway, qui route le WebSocket (architecture §1), refuse
  d'office une connexion sans jeton une fois réglée. Changer l'abonnement d'un
  canal temps réel demande bien plus qu'un numéro dans une URL (AUTH-2) :
  quasi aucun utilisateur n'y pensera. La technologie temps réel reste à
  choisir.
- Impact 2 : une seule livraison vue par une autre personne, vite réglé, comme
  AUTH-2 ; le jeton expiré ne montre que sa propre livraison (impact 1). Il
  monterait à 3 si le canal diffusait toutes les positions à tous les abonnés.

**ISOL-1, un service se sert des accès d'un autre (base ou messages) : 1×1**
- Fusionné avec l'ancien ISOL-2 (comptes RabbitMQ) le 17/12 : son cas, un
  service qui publie par erreur un faux `PaymentAuthorized`, n'était pas
  réaliste, et sa raison était la même (moindre privilège).
- Cas : le chart Helm de Payment est copié de celui d'Order sans changer
  l'adresse de la base, et Payment lance ses migrations dans la base d'Order ;
  plus rarement, un pod compromis se sert des accès RabbitMQ d'un autre service.
- Probabilité 1 : choix de l'équipe ; le pod compromis est un concours de
  circonstances inhabituel. Le compte par service est le mécanisme testé.
- Impact 1 : choix de l'équipe ; le plus souvent, l'erreur se voit tout de
  suite (Payment échoue au démarrage) et se corrige vite. Un faux paiement
  publié par un pod compromis donnerait 3.

**ISOL-5, Keycloak, une base ou la gateway tombent : 2×3**
- Cas : un vendredi à 12 h 15, le pod de la gateway manque de mémoire et
  redémarre : plus personne ne commande, les livreurs ne mettent plus à jour
  leurs missions ; ou le pod PostgreSQL d'Order tombe.
- Probabilité 2 : un pod qui redémarre arrive quelques fois en service, surtout
  au pic. Kubernetes relance d'office un pod tombé : la panne dure le temps du
  redémarrage.
- Impact 3 : la gateway est le seul point d'entrée, sa panne touche tous les
  clients au pic ; une base tombée bloque tout son service. Keycloak seul
  donnerait plutôt 2 : les jetons émis restent valables.

**RES-1, service, base ou console joignable de l'extérieur : 1×3**
- Cas : pour déboguer, quelqu'un passe la console RabbitMQ en `NodePort` dans
  les values Helm, et le réglage reste : on y voit les messages (adresses,
  montants) et on peut en publier.
- Probabilité 1 : un Service Kubernetes est d'office en `ClusterIP`, joignable
  seulement depuis le cluster (note `docs/recherches/test-strategy.md`) ;
  l'exposer demande un changement volontaire, puis l'oubli de le retirer.
- Impact 3 : une base ou une console exposée fait fuir les données de tous les
  clients, ou permet de publier un faux paiement.

**DEV-2, dépendance ou image vulnérable : 3×2**
- Cas : l'image de base de Payment, ou une bibliothèque JSON d'un service,
  reçoit une faille haute publiée pendant le projet ; personne ne la voit et
  l'image part sur le cluster.
- Probabilité 3 : cinq services en trois langages, plus le web et le mobile,
  tirent des centaines de dépendances ; des failles hautes y sont publiées
  chaque semaine, et une image de base en a presque toujours une connue. Sur le
  mois du projet, c'est presque sûr.
- Impact 2 : la plupart des failles ne sont pas exploitables dans notre usage
  (fonction non appelée, cluster Minikube non exposé) ; une faille réellement
  exploitable donnerait 3, mais c'est l'exception.

**DEV-3, action de CI tierce modifiée par son auteur : 1×3**
- Cas : une action de `ci.yml` est piratée chez son auteur, qui déplace le tag
  `v4` vers du code malveillant ; au run suivant, ce code lit les secrets du
  job (`SONAR_TOKEN`, licence Gitleaks, clé Stripe de test).
- Probabilité 1 : c'est déjà arrivé à des actions connues, mais il faudrait que
  ça tombe sur une des quelques actions utilisées, pendant le mois du projet.
- Impact 3 : secrets fuités, et code étranger qui tourne avec les droits du
  dépôt.

**APP-6, pic de charge : 3×2**
- Cas : un vendredi à 12 h, le HPA d'Order est mal réglé (limites de processeur
  trop hautes) et ne passe jamais à deux pods ; la page de commande répond en
  8 secondes et quelques commandes échouent sur un délai dépassé.
- Probabilité 3 : le pic revient chaque jour, midi et soir ; le cas d'étude dit
  que l'ancienne appli ne les tient pas. Un HPA jamais essayé sous charge sera
  probablement mal réglé dès le premier mois.
- Impact 2 : le plus souvent l'appli ralentit sans tomber ; une panne totale au
  pic donnerait 3, mais elle est moins probable.

**APP-16, le livreur perd le réseau : 3×2**
- Cas : Karim livre Léa au sous-sol d'une résidence, sans réseau ; sa
  confirmation se perd et la commande reste « en cours », ou elle part deux
  fois au retour du réseau.
- Probabilité 3 : des livreurs en ville (ascenseurs, parkings, zones blanches),
  sur 150 restaurants : une coupure pendant une livraison arrive chaque jour.
- Impact 2 : une seule livraison touchée, réglée à la main ; pas d'argent en
  jeu, le paiement est capturé à l'acceptation de la mission. Le doublon donne
  au pire deux `DeliveryCompleted` pour la même commande.

**AUTH-6, jeton expiré côté web ou mobile : 2×1**
- Cas : Léa compose son panier pendant 10 minutes puis clique « payer » : son
  jeton a expiré, l'API répond 401 et l'appli la renvoie à la connexion ; ou
  Karim, à mi-livraison, ne peut plus confirmer.
- Probabilité 2 : vu le nombre d'utilisateurs, ça arrivera, mais Keycloak
  fournit d'office un jeton de renouvellement, ce qui rend le cas bien plus
  rare.
- Impact 1 : gêne légère pour un utilisateur à la fois (se reconnecter,
  relancer l'action), sans argent ni donnée en jeu.

**OBS-1, incident inaperçu : 1×2**
- Cas : la commande de Léa passe en `MANUAL_INTERVENTION` un mardi soir et
  personne ne regarde le tableau de bord ; son montant reste bloqué jusqu'à ce
  qu'elle appelle le service client le lendemain. Ou un message part dans la
  file des messages non traitables sans que personne le voie.
- Probabilité 1 : le passage en `MANUAL_INTERVENTION` sera très rare. Aucun
  outil ne prévient d'office : Prometheus et Grafana n'alertent que sur une
  règle écrite.
- Impact 2 : le plus souvent une seule commande, vue en retard grâce à la
  plainte de la cliente et réglée à la main. Une panne massive et silencieuse
  donnerait 3, mais les clients la signaleraient vite.

**APP-5, montant faux, commande vide, disponibilité fausse : 2×2**
- Cas : Léa retire plus d'articles qu'elle n'en a mis et valide un panier à
  -1 article, avec un total négatif ou nul ; ou le prix d'un plat change pendant
  sa commande et elle paie l'ancien prix.
- Probabilité 2 : l'interface évite la plupart de ces cas, mais l'API ne refuse
  une quantité négative que si la validation est écrite : rien ne le fait
  d'office. Quelques fois en service.
- Impact 2 : une commande à la fois, remboursée ou corrigée à la main, comme
  AUTH-2. Une formule du total fausse pour tous donnerait 3, mais se verrait
  dès les premières commandes.
