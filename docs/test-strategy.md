# Stratégie de tests du POC GoodFood

Ce document répond à la tâche « définir la stratégie de tests » de
[Intégration, qualité et exploitation](qualite-exploitation.md#2-qualité-sécurité-et-tests)
(ticket GF-73). Il dit quels risques on teste, avec quel type de test, à quel
moment de la [chaîne CI/CD](ci-cd.md), et ce qu'on choisit de ne pas tester.

Principe retenu : **aucune erreur n'est acceptée sur les parcours critiques**
(commande, paiement, livraison), sur les règles métier ni sur la sécurité, dans
le périmètre du POC fixé par le [cadrage](cadrage-poc.md). On allège seulement
ailleurs, là où un bug reste léger et se corrige vite (§9). Un risque qui ne se
pose que pour l'application complète, hors de ce cadrage, est accepté et listé
au §9 avec la raison tirée du cadrage.

## 1. Contexte et périmètre

- Une franchise de 150 restaurants fait 80 % de son chiffre en ligne : une
  commande perdue, un double débit, une fuite de données ou une panne au pic du
  midi coûtent de l'argent et des appels au support.
- Le POC couvre Catalog, Order, Saga, Payment et Delivery, l'application web et
  l'application mobile du livreur ([cadrage](cadrage-poc.md)). Notification est un
  bonus.
- Trois langages, une base par service, RabbitMQ entre les services, Keycloak
  pour les identités, Stripe en sandbox et un Mock déterministe pour le
  paiement, Minikube et Helm ([architecture](architecture-technique.md)).
- Équipe de 3 développeurs, rendu le 8 janvier 2027.

## 2. Attributs de qualité visés (ISO/IEC 25010:2023)

Priorité 1 : une défaillance coûte de l'argent ou la confiance des clients.
Priorité 2 : elle dégrade le service sans perte directe. Priorité 3 : elle
ralentit l'équipe.

| Attribut | Ce qu'il veut dire pour GoodFood | Pourquoi ici | Priorité | Risques (§3) |
|---|---|---|---|---|
| Fiabilité | Une commande payée va toujours jusqu'au bout, une seule fois, même après une panne | 80 % du chiffre passe en ligne : une commande perdue ou payée deux fois, c'est de l'argent rendu et un appel au support | 1 | APP-1, APP-3, APP-4, APP-8, APP-11 à APP-16, ISOL-4, ISOL-5, DEV-5 |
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
le catalogue en lecture seule) comptent, sauf le mécanisme que le
test vérifie (pour APP-1, la clé d'idempotence ne baisse pas la cote). Les
protections que les frameworks donnent d'office, sans code à nous (gestion
d'erreur, nouvelles tentatives), comptent aussi. Le risque résiduel se mesure
quand les tests existent, à la revue des cotes du §8 (échelle et méthode
retenues le 17/12). La probabilité des risques du produit (APP, AUTH, ISOL,
RES, OBS) se juge sur l'application en service, au rythme de 150 restaurants ;
celle des risques de développement (DEV), sur la durée du projet.
Chaque cote est justifiée, avec un cas, en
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
| APP-1 | Double commande ou double paiement : double clic, nouvelle tentative après un timeout, message relivré ou reçu par deux pods | 3×3 | Unitaire : clé d'idempotence. Intégration, vraie base et vrai RabbitMQ : la même requête envoyée deux fois en même temps donne une commande ; le même message rejoué N fois donne un paiement ; le même message livré en même temps à deux consommateurs (deux instances du service sur la même file) donne un seul paiement | PR |
| APP-2 | Commande modifiée dans le navigateur : prix changé, ou article marqué indisponible dans le catalogue ajouté quand même | 2×3 | Catalog valide la commande dans la Saga avant le paiement (choix du 16/12, voir §10). Unitaire : prix envoyé différent du catalogue, article indisponible dans le catalogue, donc refus. Intégration : la Saga annule sur un refus, sans paiement ; si Catalog ne répond pas, annulation après un nombre d'essais borné | PR |
| APP-4 | Refus ou timeout du paiement mal traités | 3×3 | Le client est débité en une fois, à la commande (décision D-23, voir §10). Unitaire : classement de chaque réponse. Un timeout n'est lu ni comme un succès ni comme un refus : après un nombre d'essais borné avec la même clé d'idempotence, Payment relit le statut. Débité : la commande continue. Non débité : le paiement est annulé, puis la commande, et le client est prévenu que rien n'a été débité. Statut toujours inconnu : l'annulation est réessayée, puis `MANUAL_INTERVENTION` avec alerte (OBS-1). Débit confirmé après l'annulation de la commande : `MANUAL_INTERVENTION` avec alerte, et remboursement à la main (D-27). Intégration avec le Mock, qui imite le débit et l'annulation : succès, refus, timeout avant et après le débit ; aucun cas ne laisse sans alerte un client débité pour une commande annulée | PR |
| APP-5 | Montant faux, commande vide, règle de disponibilité fausse | 2×2 | Unitaire pur, valeurs limites : 0 et 1 article, quantité négative, prix à 0, calcul du total, prix et libellé figés à la commande | PR |
| APP-17 | Stripe (sandbox) ne se comporte pas comme le Mock : webhook mal signé accepté, webhook reçu deux fois ou dans le désordre, statut mal relu après un timeout | 2×3 | Intégration, avec des webhooks fabriqués par le test : un webhook mal signé ou sans signature est refusé ; le même webhook reçu deux fois ne change l'état qu'une fois ; un webhook plus ancien reçu après un plus récent ne fait pas reculer le statut ; un webhook d'un paiement inconnu est ignoré. Après déploiement, contre le sandbox Stripe réservé à la CI, clé injectée par un secret, webhooks reçus par `stripe listen` : un vrai webhook fait avancer le bon paiement ; après un timeout, la relecture du statut donne la bonne réponse ; un paiement confirmé deux fois ne débite qu'une fois, et un paiement annulé ne se débite plus. Les mêmes cas tournent contre le Mock et contre Stripe, et doivent donner le même résultat : c'est ce qui prouve que le Mock remplace bien Stripe | PR, après déploiement |

**Saga et livraison**

| # | Risque | P×I | Tests | Étage |
|---|---|---|---|---|
| APP-3 | Commande payée perdue ou bloquée dans la Saga : pod redémarré, message acquitté avant l'écriture, compensation qui échoue | 2×3 | Unitaire : chaque transition de la machine d'états, valide et invalide. Intégration : arrêt du consommateur avant puis après l'écriture, relivraison sans doublon. Après déploiement : pod de la Saga tué au milieu d'une commande, qui finit dans un état connu | PR, après déploiement |
| APP-8 | Deux livreurs acceptent la même course | 2×2 | Intégration avec une vraie MongoDB : N acceptations simultanées donnent un succès et des refus clairs ; une mission qui n'est plus `AVAILABLE` ne s'accepte pas. Un test instable se corrige, il ne sort pas du blocage | PR |
| APP-11 | Repas jamais livré, client débité : création de la livraison impossible | 2×3 | Intégration : la création de livraison échoue à chaque essai, puis la Saga passe en `MANUAL_INTERVENTION` ([architecture](architecture-technique.md), §4) avec la raison de l'échec, et une alerte part (OBS-1) : le client est déjà débité (D-23), une personne doit le rembourser (D-24). Après déploiement : Delivery arrêté pendant une commande, la commande finit dans cet état et l'alerte se voit sur le tableau de bord | PR, après déploiement |
| APP-12 | Événement jamais envoyé : la base est écrite, puis le pod meurt avant la publication sur RabbitMQ | 2×3 | Chaque service écrit l'événement dans sa base, dans la même transaction que la donnée, puis un relais le publie (_transactional outbox_, voir §10). Intégration : RabbitMQ coupé juste après l'écriture, l'événement part à son retour, et le consommateur ne le traite qu'une fois. Après déploiement : pod d'Order tué juste après la création d'une commande | PR, après déploiement |
| APP-13 | Message qui échoue toujours : il bloque la file, ou il est perdu | 1×1 | Intégration : un message qui fait échouer le consommateur à chaque fois est essayé N fois, puis mis dans la file des messages non traitables ; les messages suivants passent ; une fois la cause corrigée, il est rejoué depuis cette file, sans doublon. Un message dans cette file déclenche une alerte (OBS-1) | PR |
| APP-14 | Une étape de la Saga attend une réponse qui ne vient jamais (Payment ou Delivery muet) | 2×3 | Unitaire : chaque étape a un délai ; une fois dépassé, la Saga suit la transition prévue (nouvel essai, compensation ou `MANUAL_INTERVENTION`). Intégration : Payment puis Delivery ne répondent plus, aucune commande ne reste dans un état intermédiaire au-delà du délai | PR |
| APP-15 | Messages reçus dans le désordre ou très en retard : livraison créée après une annulation, position GPS plus ancienne que la dernière, réponse arrivée au moment où le délai de l'étape expire | 2×3 | Unitaire : un événement qui ne correspond plus à l'état courant est ignoré et tracé, sans faire reculer l'état, sauf un paiement reçu après l'annulation, qui passe en `MANUAL_INTERVENTION` car le client est débité (D-27) ; une position plus ancienne que la dernière n'écrase pas celle-ci. Intégration : les mêmes messages envoyés dans l'ordre inverse donnent le même état final ; sur une vraie base, le délai d'une étape expire au moment où sa réponse arrive, et une seule des deux transitions est appliquée, l'autre suit la règle ci-dessus | PR |

**Parcours, charge et usage**

| # | Risque | P×I | Tests | Étage |
|---|---|---|---|---|
| APP-6 | Pic de charge : erreurs ou latence trop haute, pas de passage à plusieurs pods | 3×2 | Charge sur Minikube avec le Mock : aucune commande en erreur, aucun double paiement et 95 % des réponses en une seconde au plus (bloquant) ; démonstration du HPA | Après déploiement ; charge complète à la demande |
| APP-7 | Parcours complet cassé alors que chaque service est vert | 2×3 | Bout en bout sur Minikube : parcours nominal (commande, paiement, livraison, clôture) et parcours d'échec critiques (paiement refusé, double clic sur « Valider »). Parcours de commande sur les moteurs de Chrome et de Safari. Côté livreur, le même parcours passe par l'appli mobile, sur un émulateur : connexion, acceptation, récupération, positions, confirmation de livraison | Après déploiement ; pour l'appli mobile, avant une démonstration et à chaque montée de Capacitor (D-61) |
| APP-10 | Un client ne peut pas commander au clavier ou avec un lecteur d'écran | 2×2 | Contrôle automatique de l'accessibilité des composants et des pages du parcours de commande (critère de GF-57) | PR |
| APP-16 | Le livreur perd le réseau pendant une livraison : confirmation perdue, ou envoyée deux fois au retour du réseau | 3×2 | Unitaire, appli mobile : les étapes confirmées hors réseau sont gardées, puis envoyées au retour, dans l'ordre. Elles partent sans clé d'idempotence : Delivery reconnaît une étape déjà faite. Intégration : la même confirmation reçue deux fois donne un seul `DeliveryCompleted`. Bout en bout : réseau de l'émulateur coupé puis rétabli pendant la livraison, la livraison se clôture une seule fois | PR ; pour le bout en bout, comme l'appli mobile d'APP-7 |

**Échanges entre services**

| # | Risque | P×I | Tests | Étage |
|---|---|---|---|---|
| APP-9 | Un format de message change et casse un autre service | 2×2 | Contrat : chaque message produit et consommé est validé contre son schéma versionné dans `apis/` ; une version inconnue va dans la file des messages non traitables | PR |

### 3.2 Authentification et autorisation

| # | Risque | P×I | Tests | Étage |
|---|---|---|---|---|
| AUTH-1 | Un appel passe sans identité valide : jeton absent, expiré ou mal signé, service appelé directement sans passer par la gateway | 2×3 | Intégration par service, avec des JWT de test : chaque cas répond 401. Seule la route des webhooks Stripe de Payment se passe de JWT (décision du 18/12) ; elle refuse toute requête sans signature valide (APP-17) | PR |
| AUTH-2 | Un utilisateur agit sur ce qui ne lui appartient pas : commande d'un autre client, mission d'un autre livreur, action d'un autre rôle | 2×2 | Intégration par service, avec des JWT de test de chaque rôle (`CUSTOMER`, `COURIER`, `ADMIN`) : chaque cas répond 403 | PR |
| AUTH-4 | Un jeton ou une donnée sensible écrits dans les logs | 2×3 | Intégration : les logs d'une requête authentifiée ne contiennent ni l'en-tête `Authorization` ni le jeton | PR |
| AUTH-5 | Le suivi en temps réel montre la livraison d'un autre client, ou reste ouvert avec un jeton expiré | 1×2 | Intégration, à travers la gateway : une connexion sans jeton est refusée ; le client A ne reçoit aucune position de la commande du client B ; à l'expiration du jeton, la connexion se ferme. Coupure de la connexion : le client se reconnecte, ou passe au repli prévu (relecture régulière du statut) | PR |
| AUTH-6 | Le jeton expire côté web ou mobile, en pleine commande ou en pleine livraison | 2×1 | Unitaire, web et mobile : sur un 401, le jeton est renouvelé puis la requête rejouée une seule fois ; si le renouvellement échoue, retour à la connexion sans perdre le panier ni l'action en cours du livreur. Bout en bout : Keycloak de test réglé avec une durée de jeton courte, le parcours de commande et celui du livreur vont jusqu'au bout | PR, après déploiement |

### 3.3 Isolation des services

| # | Risque | P×I | Tests | Étage |
|---|---|---|---|---|
| ISOL-1 | Un service mal réglé se sert de la base d'un autre : il la lit ou la modifie | 1×1 | Après déploiement : le compte de base de chaque service est refusé sur les bases des autres (un compte par service, §1 de [qualite-exploitation](qualite-exploitation.md)) | Après déploiement |
| ISOL-3 | Un service reçoit les secrets d'un autre (par exemple la clé Stripe hors de Payment) | 2×2 | Contrôle du rendu des charts Helm : chaque pod ne monte que ses propres secrets | PR |
| ISOL-4 | Un service en panne ou surchargé entraîne les autres | 2×2 | Contrôle des charts : chaque pod a des limites de processeur et de mémoire. Après déploiement : Notification arrêtée, les commandes continuent | PR, après déploiement |
| ISOL-5 | Keycloak, une base ou la gateway tombent | 2×3 | Après déploiement. Keycloak arrêté : les jetons déjà émis restent acceptés jusqu'à leur expiration (clés de signature gardées en cache), une nouvelle connexion est refusée avec un message clair, aucune commande en cours n'est perdue. Base d'Order arrêtée : Order répond 503 et sort du trafic par sa sonde, les autres services continuent, les messages attendent dans RabbitMQ et sont traités au retour. Redis arrêté : Catalog et Order répondent toujours (GF-106). Le pod de la gateway tué : Kubernetes le relance et le service revient ; pendant le redémarrage tout est coupé, limite acceptée le 18/12. Sous charge, le HPA de la gateway ajoute un pod (voir §10) | Après déploiement |

### 3.4 Réseau

| # | Risque | P×I | Tests | Étage |
|---|---|---|---|---|
| RES-1 | Un service, une base ou une console d'administration (RabbitMQ, Keycloak) joignable depuis l'extérieur du cluster | 1×3 | Après déploiement : depuis l'extérieur, seule la gateway répond ; tout le reste refuse la connexion | Après déploiement |
| RES-2 | CORS ouvert à toutes les origines | 2×1 | Intégration : une requête venant d'une origine inconnue est refusée | PR |
| RES-4 | Faille web classique sur la gateway (en-têtes de sécurité manquants, injection) | 1×3 | Intégration : une valeur piégée dans le tri ou un filtre d'Order est refusée, sans erreur SQL dans la réponse ; une requête à la gateway revient avec ses en-têtes de sécurité. Après déploiement : scan dynamique (DAST), le scan d'API ZAP, actif, sur les contrats OpenAPI, avec le jeton de `demo-client` et le Mock de paiement ; une alerte haute bloque | PR, après déploiement |

### 3.5 Développement et livraison

| # | Risque | P×I | Tests | Étage |
|---|---|---|---|---|
| DEV-1 | Un secret ou un fichier `.env` commité | 2×3 | Recherche de secrets avant le commit (hook, pour le confort, contournable) et dans la CI (la vraie barrière) : tout l'historique du commit contrôlé à chaque PR et à chaque push, celui de toutes les branches le lundi et à la main. En cas de fuite : [le secret est changé](../infra/minikube/README.md#si-un-secret-a-fuité) | Avant le commit, PR |
| DEV-2 | Une dépendance ou une image vulnérable | 3×2 | Scan des dépendances et de la configuration (échec sur les failles critiques et hautes), scan de l'image de chaque module, mises à jour de Dependabot. Les [images prises toutes faites](ci-cd.md#images-prises-toutes-faites) ne sont pas scannées : DL-54 du [livret](livret-scrum.md) | PR, après déploiement, chaque semaine |
| DEV-3 | Une action de CI tierce modifiée par son auteur | 1×3 | Chaque action, et celles qu'elle appelle, est figée sur un commit par le fichier de verrouillage, que GitHub applique au lancement. Vérifié avant le commit (hook, pour le confort, contournable) et à chaque PR, en ligne, par `verify-actions-lockfile.yml` (la vraie barrière) | Avant le commit, PR |
| DEV-4 | Réglages du dépôt affaiblis sur la recette : branche `dev` non protégée, `ci-gate` non obligatoire sur `dev` | 1×1 | Contrôle des réglages par l'API GitHub ; un écart ouvre une alerte | Chaque semaine |
| DEV-5 | Une mise à jour casse la recette, qui garde ses données (migration de base) | 2×1 | Après déploiement : mise à jour depuis la version précédente, sur une base qui contient déjà ses données, en plus du déploiement sur un Minikube vierge | Après déploiement |
| DEV-6 | Réglages du dépôt affaiblis sur `main`, la version rendue et montrée à la soutenance : branche `main` non protégée, `ci-gate` non obligatoire, permissions des workflows trop larges | 1×3 | Contrôle des réglages par l'API GitHub ; un écart ouvre une alerte | Chaque semaine |

### 3.6 Exploitation

| # | Risque | P×I | Tests | Étage |
|---|---|---|---|---|
| OBS-1 | Un incident passe inaperçu : commande en `MANUAL_INTERVENTION`, message dans la file des messages non traitables, échecs de paiement en hausse | 1×2 | Après déploiement : chaque cas, provoqué volontairement (APP-11, APP-13, refus en série du Mock), déclenche son alerte et se voit sur le tableau de bord | Après déploiement |
| OBS-2 | Un pod malade reçoit encore du trafic, ou les métriques manquent pendant la démonstration | 2×2 | Contrôle des charts : chaque pod a ses sondes de vie et de disponibilité. Après déploiement : chaque service expose ses métriques, et un service dont la base est coupée passe « non prêt » (ISOL-5) | PR, après déploiement |
| OBS-3 | Impossible de suivre une commande d'un service à l'autre | 2×1 | Intégration : le `correlationId` reçu par la gateway ou dans un message se retrouve dans les logs et dans chaque message émis. Bout en bout : une commande se retrouve dans les logs de tous les services avec le même `correlationId` | PR, après déploiement |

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
| Intégration | Un service avec sa base et RabbitMQ en conteneur | APP-1 à APP-4, APP-8, APP-11 à APP-17, AUTH-1, AUTH-2, AUTH-4, AUTH-5, RES-2, RES-4, OBS-3 |
| Contrat | Un message conforme à son schéma, des deux côtés ; le Mock conforme à Stripe | APP-9, APP-17 |
| Contrôle de configuration | Charts, workflows et réglages conformes | ISOL-3, ISOL-4, DEV-2 à DEV-4, DEV-6, OBS-2 |
| Après déploiement | Isolation, exposition, droits, mise à jour, alertes et métriques sur le cluster | ISOL-1, ISOL-4, RES-1, RES-4, DEV-5, APP-17, OBS-1, OBS-2 |
| Bout en bout | Le parcours entier, sur le cluster déployé, côté client et côté livreur | APP-7, APP-16, AUTH-6, OBS-3 |
| Charge | Pas d'erreur sous le pic, passage à plusieurs pods | APP-6 |
| Résilience | Reprise après une panne provoquée | APP-3, APP-11, APP-12, ISOL-4, ISOL-5, §7 |

## 5. Doublures et environnements

- **Paiement** : le Mock déterministe en CI et en charge (succès, refus,
  timeout, sans Internet) ; un sandbox Stripe pour la démonstration. Après le
  déploiement, les mêmes cas tournent contre un sandbox Stripe réservé à la CI
  (APP-17), pour prouver que le Mock lui ressemble ; chaque développeur a son
  propre sandbox, pour que la CI ne reçoive pas ses événements. Stripe en
  production n'est pas testé (§9).
- **Base et broker** : jamais simulés dans les tests d'intégration, toujours en
  conteneur.
- **Identités** : des JWT de test signés pour chaque rôle, jamais de vrai jeton.
  Après le déploiement, le vrai Keycloak du cluster émet les jetons.
- **Appli mobile** : un émulateur pour le bout en bout, avec une coupure du
  réseau provoquée (APP-16). Il ne tourne pas à chaque déploiement : sur un poste
  avant une démonstration, et dans GitHub quand Dependabot monte Capacitor
  (décision D-61 du [livret](livret-scrum.md)).
- **Après déploiement, bout en bout, charge et pannes** : Minikube vierge,
  déployé par Helm.

## 6. Données de test

- Catalogue préchargé (GF-34) et utilisateurs de test par rôle, recréés à
  chaque environnement vierge.
- Chaque test d'intégration crée ses propres données : aucun test ne dépend de
  l'ordre des autres.
- Aucune vraie carte (cartes de test des sandboxes Stripe seulement), aucun
  secret ni jeton dans Git ni dans les logs.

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
  D --> X[Isolation, exposition,<br/>droits, mise à jour,<br/>sandbox Stripe,<br/>scan d'API ZAP]
  X --> E[Bout en bout<br/>API et web]
  E --> P[Pannes provoquées<br/>et alertes]
  P --> L[Charge réduite]
  N[Chaque nuit] --> M[Mutation]
  W[Chaque semaine] --> R[Scans, réglages<br/>du dépôt]
```

| Étage | Contenu | Déclencheur | Bloque | Durée cible |
|---|---|---|---|---|
| Avant le commit | Recherche de secrets, clé du ticket dans le message (DEV-1) | Hook local | Le commit, mais contournable : la CI refait le contrôle | Quelques secondes |
| PR | Unitaires, intégration, contrats, authentification, CORS, logs, accessibilité, scans, contrôle des charts et des workflows, Quality Gate | `ci.yml`, `security.yml`, à chaque PR | La fusion : les rulesets de `dev` et `main` exigent `ci-gate` et les scans, et celui de `dev` le Quality Gate ([ci-cd](ci-cd.md#3-protection-de-dev-et-main) §3) | Unitaires < 2 min, intégration < 5 min (piste du cours, à confirmer par mesure) |
| Après déploiement | Isolation, exposition, mise à jour (DEV-5), sandbox Stripe de la CI et ses webhooks (APP-17), scan d'API ZAP (RES-4), bout en bout par l'API et par le site, pannes provoquées et leurs alertes, charge réduite sans erreur | `cd.yml` | La livraison | À mesurer |
| Chaque nuit | Mutation sur les règles métier critiques (Order, Saga, Payment, règle de prix de Catalog) | À créer | Rien : le score est suivi (§8) | — |
| Chaque semaine | Scans complets, réglages du dépôt (DEV-2, DEV-4, DEV-6) | `security.yml` (planifié), contrôle des réglages à créer | Rien : un écart ouvre une alerte | — |
| Montée de Capacitor | Bout en bout de l'appli mobile, sur un émulateur (APP-7, APP-16) | `courier-phone.yml`, sur la PR de Dependabot, ou à la main | Rien : le résultat se lit dans la PR | 10 à 13 min (mesuré le 31/12/2026) |
| À la demande | Charge complète et démonstration du HPA ; démonstration d'une chaîne bloquée | Manuel, dont `demo-failure.yml` | Rien | — |

**Pannes provoquées après le déploiement** : un pod de la Saga tué, un pod
d'Order tué juste après une création (APP-12), RabbitMQ arrêté puis relancé,
Payment qui répond lentement, Delivery arrêté (APP-11), Keycloak arrêté, la base
d'Order arrêtée, un pod de la gateway tué (ISOL-5), Notification arrêtée, Redis
arrêté : Catalog et Order répondent toujours (GF-106). Après chaque panne,
chaque commande finit dans un état connu (livrée, annulée ou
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
| Après déploiement | Rapport du bout en bout (capture ou vidéo de chaque échec) ; état final de chaque commande après chaque panne provoquée ; alertes reçues ; rapport du scan d'API ZAP | Joints au run de `cd.yml` |
| Charge et HPA | Rapport de charge ; paiement de chaque commande ; nombre de pods avant, pendant et après le pic ; tableau de bord | Joints au run, captures gardées pour la soutenance |
| Chaîne bloquée | Un run rouge pour chaque scénario de `demo-failure.yml` : test qui échoue, Quality Gate, dépendance vulnérable, secret détecté, déploiement raté | Historique des runs |
| Chaque nuit, chaque semaine | Score de mutation ; résultat du contrôle des réglages | Joints au run |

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
- Une anomalie bloquante de Sonar ou d'un scan de la PR se traite avant la
  fusion, pas après. Une alerte du scan d'API ZAP, qui tourne après la fusion,
  suit le point précédent.
- À chaque rétrospective de sprint, l'équipe relit les indicateurs et revoit les
  cotes P×I ; les changements sont notés dans le [livret Scrum](livret-scrum.md).

### Deuxième solution CI/CD

La seconde solution est Jenkins ([CI/CD](ci-cd.md#seconde-solution-cicd--jenkins)).
Elle refait de l'étage PR les scans de Gitleaks et de Trivy et, pour les modules
.NET seulement, la construction et les tests. Elle ne refait ni l'analyse Sonar
(l'offre gratuite ne couvre que `dev` et les PR qui la visent,
[sonar.md](sonar.md)), ni le contrôle des charts, ni celui des workflows, et son
scan de Trivy ne lit pas toutes les bibliothèques Java
([Jenkins](../infra/jenkins/README.md#limites)). La comparaison porte sur ce que
les deux font : durée, résultat identique, lisibilité d'un échec.

## 9. Ce qu'on ne teste pas, ou qu'on teste moins, et pourquoi

Rien dans le premier tableau ne touche un parcours critique, une règle métier
ni une protection de §3.2 à §3.6. Les risques qui sortent du cadrage du POC
sont listés à part, dans le second tableau.

| Allègement | Pourquoi | Ce qui ferait y revenir |
|---|---|---|
| Pas de test unitaire dédié pour la plomberie sans logique (objets de transfert, conversions, configuration) | Les tests d'intégration la traversent ; une erreur s'y voit tout de suite | Une conversion qui porte une règle |
| Écrans hors parcours critique (accueil, profil, historique) et affichage de la carte dans l'appli livreur : tests de composant seulement | Un défaut y est visible et sans perte d'argent ; le parcours du livreur lui-même est testé de bout en bout (APP-7, APP-16) | Un écran qui entre dans un parcours critique |
| Un seul moteur de navigateur hors parcours de commande | Le parcours de commande est déjà testé sur deux moteurs (APP-7) | Un défaut propre à un navigateur signalé |
| Pas de seuil de couverture bloquant, pas d'obligation d'un test par classe, mutation limitée aux règles critiques | Ces conventions ralentissent sans protéger d'un risque de §3 | Un défaut échappé dans du code non testé |
| Notification (bonus) : test du contenu, et du tri des réponses de Mailjet contre un faux serveur ; pas de test avec le vrai Mailjet | Un e-mail perdu ne bloque pas la commande (ISOL-4 le vérifie) | Notification qui entre dans le périmètre |
| Pas de contrats écrits par les consommateurs, seulement la validation par schéma des deux côtés (APP-9) | Une seule équipe tient tous les services : le schéma commun suffit | Un consommateur extérieur à l'équipe |
| Trafic non chiffré entre les pods | Le cluster tourne sur un poste local ; l'entrée par la gateway reste le seul point exposé (RES-1) | Un déploiement hors poste local |
| Pas de test d'intrusion complet, seulement le scan d'API ZAP, qui ne voit que les routes et les paramètres déclarés dans les contrats OpenAPI (RES-4) | Les risques de §3.2 à §3.4 sont déjà testés un par un | Une mise en production |
| Textes des messages d'erreur et mise en page | Fragiles, ils ne protègent aucune règle métier | — |
| Pas de limite de temps de réponse pour la charge réduite, après un déploiement (APP-6) | Quand cette charge a été écrite, une seule mesure existait sur les machines de GitHub, et une limite inventée ne prouve rien. Il y en a 29 au 28/12 : 95 % des réponses en 389 ms au plus ([mesures](recherches/load-testing-tools.md#essais-26122026-clusters-jetables-de-4-cpu-et-6-144-mio-sous-linux)). L'essai complet, lui, a la sienne depuis sa première mesure (D-52 du [livret](livret-scrum.md)) | La limite se choisit maintenant : elle est à décider |
| Stripe en production : aucun test avec un compte réel | Le sandbox Stripe suffit pour le POC et il est testé (APP-17) ; un test court avec le compte réel suffira au passage en production (risque accepté le 17/12) | Passage en production |
| Litiges, remboursements hors Saga | Hors du périmètre du POC ([cadrage](cadrage-poc.md)) | Passage en production |

### Risques hors du cadrage du POC, acceptés

Ces risques ne se posent que pour l'application complète : le
[cadrage](cadrage-poc.md), qui reprend nos notes et les conseils donnés à
l'oral, ne demande pas la fonction ou l'environnement dont ils dépendent. Ils
sont acceptés pour le POC, sans test (décision du 18/12). Ils servent à l'oral
pour dire ce qu'il faudrait ajouter avant une mise en production.

| Risque accepté | Pourquoi il sort du POC (cadrage) | Ce qui ferait y revenir |
|---|---|---|
| Commande sur un prix ou une disponibilité périmés : le menu change pendant qu'un client commande (partie retirée d'APP-2) | Le catalogue est « préchargé » (§3.1) et son API ne fait que lire (GF-35 : `GET` seulement) ; Restaurant Service et Local Assortment Service sont hors POC (§4) : personne ne change le menu pendant la démonstration | Un rôle ou un service qui modifie le catalogue |
| Aucun livreur n'accepte la mission dans un délai donné (partie retirée d'APP-11) | Le POC a un livreur de démonstration (`demo-livreur`, GF-30) ; aucun délai d'acceptation n'est demandé | Plusieurs livreurs réels |
| Un livreur accepte la mission puis ne livre pas : la cliente est débitée sans repas, puisque le prélèvement se fait à la commande (APP-4) | Le cadrage (GF-51) et l'[architecture](architecture-technique.md) (§4) ne prévoient qu'un échec côté livraison, la création impossible ; la reprise d'une mission abandonnée n'est pas demandée. Dans le POC, ce cas se règle à la main | Passage en production |
| Une cliente débitée dont la livraison n'a pas pu être créée attend d'être remboursée à la main, sans être prévenue (partie d'APP-11, acceptée le 23/12) | Le cadrage (GF-42) et l'[architecture](architecture-technique.md) (§4) demandent une intervention manuelle, pas un remboursement automatique (D-23 et D-24 du [livret](livret-scrum.md#5-décisions-déquipe)) | Le remboursement automatique (GF-104), à avancer si Delivery refuse des adresses hors zone |
| Le livreur confirme la livraison sans être à l'adresse | Le cadrage demande un bouton de confirmation de livraison (GF-59), sans preuve de livraison | Passage en production |
| La cliente annule sa commande après le prélèvement | Le parcours minimal ([architecture](architecture-technique.md), §3) n'a pas d'annulation par la cliente | Une annulation ajoutée au parcours |
| Positions GPS gardées sans limite de durée | Le cadrage demande l'heure, le livreur et l'historique de chaque position, et l'envoi réservé au livreur de la mission (GF-52, testé par AUTH-2) ; il ne fixe pas de durée de conservation. Une position envoyée après la fin de la mission est refusée. Les données sont celles de la démonstration, recréées à chaque environnement (GF-72) | Passage en production avec de vrais livreurs |
| Prix, devise ou TVA propres à chaque pays (France, Belgique, Luxembourg) | Un seul catalogue de démonstration préchargé (§3.1) | Plusieurs pays servis |
| Un compte créé par inscription reçoit un rôle de trop (ancien AUTH-3) | Pas d'inscription : les comptes sont ceux du realm de démonstration (`demo-client`, `demo-livreur`, `demo-admin`, GF-30), et Customer Service est hors POC (§4) | Une inscription ouverte aux clients |
| Un service compromis publie dans la file d'un autre, reçoit une copie de ses commandes, ou supprime un échange commun (partie retirée d'ISOL-1) | Le cadrage demande un compte par service pour PostgreSQL seulement (GF-72). RabbitMQ a quand même un compte par service, limité à ses files et aux échanges communs (GF-65, D-37) ; l'échange par défaut laisse encore publier dans toute file, le droit de lire `goodfood.commands` laisse recevoir une copie des commandes d'un autre, et le droit de créer un échange laisse aussi le supprimer | Passage en production |
| Un pod compromis joint des pods qui ne le concernent pas (ancien RES-3) | Le cluster tourne sur un poste local (« orchestration locale avec Minikube », §2) ; l'isolation demandée passe par un compte de base par service (GF-72, testé par ISOL-1) | Un déploiement hors poste local |
| Une mise à jour efface ou abîme les données de la prod (ancien DEV-7) | Pas de prod : Minikube local, fournisseur cloud hors POC (§2 et §4) | Passage en production |
| Une sauvegarde existe mais ne se restaure pas (ancien OBS-4) | Le cadrage demande une « sauvegarde minimale documentée » et des données de démonstration recréées par script (GF-72) | Passage en production |

## 10. Écarts avec l'existant et points ouverts

- **APP-2** : la validation par Catalog dans la Saga est un choix du 16/12, à
  confirmer en équipe. Elle ajoute une étape au [flux de
  l'architecture](architecture-technique.md) (§3), deux messages dans `apis/`,
  et touche GF-36 (Catalog) et GF-37 (Order).
- **APP-4** : le choix du 17/12 (autoriser à la commande, débiter quand un
  livreur accepte la mission) est remplacé par la décision D-23 du
  [livret](livret-scrum.md#5-décisions-déquipe) (23/12) : le client est débité en
  une fois, à la commande. Si la livraison échoue ensuite, une personne le
  rembourse (D-24) ; le remboursement automatique est remis à plus tard (GF-104).
  Un timeout suit toujours l'[architecture](architecture-technique.md) (§4 :
  « réessayer un nombre limité de fois, puis annuler »), après une relecture du
  statut. Chez Stripe, un paiement déjà débité ne s'annule plus, il se rembourse
  (note `docs/recherches/stripe-sandbox.md`).
- **Exigences ajoutées par cette stratégie**, qui changent la conception ;
  validées le 18/12 par Gabriel, responsable de cette validation :
  - APP-12 : la _transactional outbox_ dans chaque service qui publie ;
  - APP-14 : un délai par étape de la Saga ;
  - ISOL-5 : un HPA sur la gateway, qui démarre avec un pod et en ajoute quand
    la charge monte (décision du 18/12) ; le cadrage ne vise le HPA que sur
    Catalog (GF-80, choisi le 26/12 : D-50) ;
  - OBS-1 : des alertes, faites depuis : quatre, sur le tableau de Grafana
    ([livret](livret-scrum.md#5-décisions-déquipe), D-53) ;
  - DEV-5 : la recette garde ses données d'une version à l'autre, pour y jouer
    chaque migration sur une base remplie ;
  - APP-17 (décision du 18/12) : des webhooks Stripe, testés contre un sandbox
    réservé à la CI, dont la clé est dans les secrets de la CI ; chaque
    développeur a son propre sandbox. Dans `cd.yml`, la Stripe CLI
    (`stripe listen`) fait suivre les webhooks au cluster, que Stripe ne joint
    pas. La route des webhooks accepte une requête sans JWT, puisque Stripe n'en
    envoie pas : seule la signature la protège. C'est une exception à la règle
    « la gateway et chaque service valident le JWT », écrite dans
    l'[architecture](architecture-technique.md) ;
  - RES-4 : le scan d'API ZAP après déploiement (décision du 18/12), un outil
    que GF-75 ne liste pas. Il demande les contrats OpenAPI de GF-71
    (`apis/openapi/` a ceux de Catalog, d'Order, de Payment et de Delivery) et un
    jeton de `demo-client`, demandé à Keycloak par le job, qui ne
    doit apparaître ni dans les logs ni dans le rapport (AUTH-4 ; ce que le rapport garde des requêtes est à
    vérifier au premier essai). Il crée de vraies commandes : il tourne avec le
    Mock de paiement, jamais avec le sandbox Stripe.
- **AUTH-6** : sur le site, un `401` ne renouvelle pas le jeton et ne rejoue pas la
  requête. Le site est réglé pour renouveler le jeton avant sa fin, sans test qui le
  montre. Si un `401` arrive au moment de commander, il garde le panier et propose de
  se reconnecter : cela, un test le vérifie. L'appli du livreur, elle, renouvelle le
  jeton sur un `401` et ne rejoue l'appel qu'une fois. Si Keycloak refuse, elle ramène
  à la connexion et garde l'étape que le livreur vient de confirmer : des tests
  vérifient les trois. Le parcours du livreur a été joué avec un jeton d'une minute,
  sur un poste seulement ; celui de la commande ne l'a pas été. La CD ne joue ni l'un
  ni l'autre avec un jeton de courte durée.
- Aucun workflow de nuit (mutation) ni de contrôle des réglages du dépôt
  n'existe.
- Le [test de parcours complet](../tests/end-to-end/README.md) (APP-7) passe par
  l'API, puis par les écrans du site, sur les moteurs de Chrome et de Safari. Les
  deux jouent le parcours nominal, jusqu'à la remise du repas, et le parcours du
  paiement refusé, qui annule la commande ; le moteur de Safari ne joue que le
  premier. Le livreur y passe par l'API. Son appli a son propre essai, coupure du
  réseau comprise (APP-16), qui ne tourne pas à chaque déploiement (D-61) : un défaut
  de l'appli propre à Android peut donc entrer dans `dev` sans qu'on le voie.
  Pour OBS-3, le test par l'API retrouve la commande dans les journaux de la gateway
  et des cinq services qui la traitent, pas dans celui de Catalog, qui n'écrit pas
  encore le `correlationId`. La preuve d'un échec par les écrans est une capture,
  sans la trace de Playwright : elle garderait les jetons, et la CD est publique.
- Les [pannes provoquées](../tests/resilience/README.md) (§7) ne sont jouées qu'en
  partie. Ce qui est contrôlé après chaque déploiement :
  - APP-3, en partie : la Saga est tuée au milieu d'une commande, qui est payée une
    seule fois. L'état final n'est pas contrôlé, car personne n'y joue le livreur
    (DL-55 du [livret](livret-scrum.md)) ;
  - Order tué pendant que des commandes arrivent, et RabbitMQ arrêté puis relancé :
    aucune commande n'est perdue ni doublée, et toutes sont payées ;
  - ISOL-5, en partie : Keycloak arrêté, la gateway tuée ;
  - RES-1 : de l'extérieur du cluster, seule la gateway répond.

  Il reste Delivery arrêté (APP-11), la base d'Order ou Redis arrêtés (ISOL-5),
  Notification arrêtée (ISOL-4), Payment qui répond lentement, et les alertes
  (OBS-1). APP-12 n'est pas prouvé non plus à cet étage : l'essai contrôle
  qu'Order n'oublie aucun message, sans garantir que l'arrêt tombe entre
  l'écriture et l'envoi. La preuve est le journal de l'étape.
- **L'ordre des tests après le déploiement** n'est pas celui du schéma du §7, où la
  charge réduite vient en dernier. `cd.yml` joue la charge d'abord, puis le
  parcours par l'API, puis les pannes, puis le parcours par les écrans. La charge
  contrôle qu'aucune requête n'échoue juste après un déploiement : elle doit donc
  passer la première. Les pannes recréent les pods : elles passent après les deux
  autres. Les écrans viennent en dernier, parce qu'il faut d'abord télécharger les
  navigateurs : une panne du téléchargement ne cache alors le résultat d'aucun autre
  test.
- `tests/integration` ne contient encore qu'un README.
  Chaque service qui a du code a ses tests, mais seuls ceux de Catalog sont
  rattachés aux cas de ce document : AUTH-1 et la partie « rôle » d'AUTH-2.

## Annexe : justification des cotes

Chaque cote suit l'échelle du §3 (risque brut). Revue faite risque par risque
les 17 et 18/12, du score le plus haut au plus bas.

**APP-1, double commande ou double paiement : 3×3**
- Cas : au pic du midi, un client clique deux fois sur « Valider », ou son
  navigateur renvoie la requête après un timeout ; RabbitMQ livre deux fois le
  même `InitiatePayment`. Avec plusieurs pods, les deux copies peuvent être
  traitées en même temps : le premier pod est lent ou perd sa connexion, et
  RabbitMQ redonne le message à l'autre (« a consumer can receive a message
  that was previously delivered to another consumer », doc RabbitMQ) ; ou
  chaque pod a sa propre file liée à l'exchange et en reçoit une copie. Le
  contrôle de doublon doit donc tenir quand deux pods le font en même temps.
- Probabilité 3 : le double clic arrive chaque jour sur 150 restaurants, et
  RabbitMQ livre un message « au moins une fois » : un doublon est son
  fonctionnement normal, pas une panne.
- Impact 3 : deux commandes ou deux débits pour un repas, de l'argent pris à
  tort et remboursé par le support.

**APP-4, refus ou timeout du paiement mal traités : 3×3**
- Cas : la carte de la cliente est refusée (plafond atteint), ou Stripe répond
  trop tard.
- Probabilité 3 : un timeout est rare, mais un refus de carte arrive plusieurs
  fois par jour sur 150 restaurants. Le classement des réponses est le mécanisme
  testé : il ne baisse pas la cote.
- Impact 3 : une commande lancée sans paiement (argent perdu pour le
  restaurant), ou une cliente débitée pour une commande annulée.

**APP-2, commande modifiée dans le navigateur : 2×3**
- Le 18/12, la partie « prix ou disponibilité périmés » (cotée 3×2) est sortie
  du POC, car le catalogue est préchargé et en lecture seule (§9). Reste la
  variante, que la revue du 17/12 cotait déjà 2×3.
- Cas : une cliente change dans la requête de commande le prix du tiramisu, de
  6 € à 0,10 €, ou ajoute un plat marqué indisponible dans le catalogue.
- Probabilité 2 : il faut une cliente qui modifie la requête elle-même :
  quelques fois. La validation par Catalog est le mécanisme testé.
- Impact 3 : la commande passe au prix envoyé par le navigateur : de l'argent
  perdu pour le restaurant.

**APP-11, repas jamais livré, client débité : 2×3**
- Cas : un vendredi midi, Delivery n'arrive pas à créer la mission (MongoDB
  indisponible, pod qui redémarre en boucle). Le cas « aucun livreur n'accepte
  dans le délai » est sorti du POC le 18/12 (§9).
- Probabilité 2 : un service indisponible arrive quelques fois, comme le
  service muet d'APP-14.
- Impact 3 : la cliente est débitée dès la commande (D-23) et n'a pas de repas :
  son argent est pris à tort jusqu'à ce qu'une personne la rembourse.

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
- Impact 3 : une commande payée qui n'avance plus, cliente débitée sans repas.

**APP-7, parcours complet cassé alors que chaque service est vert : 2×3**
- Cas : Order et Payment passent leurs tests, mais la gateway envoie `/orders`
  vers un mauvais port, ou Order publie `orderId` quand la Saga attend
  `order_id` : plus aucune commande n'aboutit.
- Probabilité 2 : cinq services en trois langages, écrits par trois personnes,
  rendent une casse possible à chaque mise à jour ; en service, elle arrivera
  quelques fois, sans être quotidienne (de même sur le mois de réalisation).
- Impact 3 : quand le parcours casse, il casse pour tous les clients au pic.

**APP-12, événement jamais envoyé : 2×3**
- Cas : Payment enregistre en base que la carte est débitée ; juste avant
  l'envoi de `PaymentAuthorized`, le pod meurt ou la connexion à RabbitMQ coupe
  une seconde : la Saga n'apprend jamais que c'est payé.
- Probabilité 2 : la fenêtre entre l'écriture et l'envoi est très courte, mais
  sur des milliers de commandes au pic, une coupure finira par y tomber quelques
  fois, sans être quotidienne. L'outbox est le mécanisme testé.
- Impact 3 : cliente débitée, commande qui attend sans fin, et rien ne le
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
  payée reste « livraison en préparation » sans limite de temps.
- Probabilité 2 : un service muet arrive quelques fois en service (panne, mise à
  jour ratée), sans être quotidien. Aucun framework ne fixe d'office un délai à
  une étape de Saga : c'est le mécanisme testé.
- Impact 3 : cliente débitée et pas de repas ; si Delivery tombe, toutes les
  commandes du moment restent bloquées.

**APP-17, Stripe (sandbox) ne se comporte pas comme le Mock : 2×3**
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
- Tests (décision du 18/12) : les cas fabriqués (signature fausse, doublon,
  désordre, paiement inconnu) tournent en intégration, sans Stripe : un webhook
  mal signé ne vient jamais de Stripe. Après déploiement, un vrai webhook passe
  du sandbox de la CI au cluster par `stripe listen`, car le Minikube de la CI
  n'a pas d'adresse publique. Un sandbox réservé à la CI évite d'y recevoir les
  événements des développeurs (note `docs/recherches/stripe-sandbox.md`).
- Limite acceptée : deux runs de `cd.yml` en même temps partagent ce sandbox ;
  Payment ignore alors les paiements qu'il ne connaît pas.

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

**AUTH-5, suivi en temps réel d'une autre livraison, ou resté ouvert : 1×2**
- Cas : Léa change l'identifiant de commande dans l'abonnement du canal temps
  réel et voit le livreur de Marc approcher de chez lui ; ou son jeton expire
  pendant le suivi et la connexion reste ouverte.
- Probabilité 1 : la gateway, qui route le flux SSE (architecture §1), refuse
  d'office une connexion sans jeton une fois réglée. Changer l'abonnement d'un
  canal temps réel demande bien plus qu'un numéro dans une URL (AUTH-2) :
  quasi aucun utilisateur n'y pensera.
- Impact 2 : une seule livraison vue par une autre personne, vite réglé, comme
  AUTH-2 ; le jeton expiré ne montre que sa propre livraison (impact 1). Il
  monterait à 3 si le canal diffusait toutes les positions à tous les abonnés.

**ISOL-1, un service se sert de la base d'un autre : 1×1**
- La partie RabbitMQ (ancien ISOL-2, fusionné le 17/12) est sortie du POC le
  18/12 : le cadrage ne demande un compte par service que pour PostgreSQL (§9).
  Depuis GF-65, RabbitMQ a aussi un compte par service ; ce qu'il ne couvre pas
  reste dans les risques acceptés (§9).
- Cas : le chart Helm de Payment est copié de celui d'Order sans changer
  l'adresse de la base, et Payment lance ses migrations dans la base d'Order.
- Probabilité 1 : choix de l'équipe. Le compte par service est le mécanisme
  testé.
- Impact 1 : choix de l'équipe ; le plus souvent, l'erreur se voit tout de
  suite (Payment échoue au démarrage) et se corrige vite.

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
  job (`SONAR_TOKEN`, clé du sandbox Stripe de la CI).
- Probabilité 1 : c'est déjà arrivé à des actions connues, mais il faudrait que
  ça tombe sur une des quelques actions utilisées, pendant le mois du projet.
- Impact 3 : secrets fuités, et code étranger qui tourne avec les droits du
  dépôt.

**APP-6, pic de charge : 3×2**
- Cas : un vendredi à 12 h, le HPA de Catalog est mal réglé (limites de
  processeur trop hautes) et ne passe jamais à deux pods ; la carte s'affiche en
  8 secondes, et quelques commandes échouent sur un délai dépassé, car Order
  demande les prix à Catalog (D-17).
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
  jeu, le paiement est fait dès la commande (D-23). Le doublon donne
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
  personne ne regarde le tableau de bord ; Léa reste débitée sans repas jusqu'à
  ce qu'elle appelle le service client le lendemain. Ou un message part dans la
  file des messages non traitables sans que personne le voie.
- Probabilité 1 : le passage en `MANUAL_INTERVENTION` sera très rare. Aucun
  outil ne prévient d'office : Prometheus et Grafana n'alertent que sur une
  règle écrite.
- Impact 2 : le plus souvent une seule commande, vue en retard grâce à la
  plainte de la cliente et réglée à la main. Le débit sans repas se cote avec
  son propre risque (APP-11) ; ici, seule l'attente s'allonge. Une panne massive
  et silencieuse donnerait 3, mais les clients la signaleraient vite.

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

**APP-8, deux livreurs acceptent la même course : 2×2**
- Cas : au pic du midi, Karim et Sofia attendent devant le même restaurant. La
  même mission `AVAILABLE` apparaît sur leurs deux téléphones ; ils appuient sur
  « Accepter » à moins d'une seconde d'écart, et chacun voit « Mission
  acceptée ».
- Probabilité 2 : il faut deux appuis sur la même mission presque en même
  temps, dans un écart que le réseau mobile élargit : quelques fois au pic, pas
  chaque jour. Rien ne l'empêche d'office : MongoDB rend atomique une écriture
  sur un document, pas la suite « lire le statut, puis écrire » ; la condition
  sur le statut doit être écrite dans la mise à jour elle-même.
- Impact 2 : une commande touchée : un livreur se déplace pour rien, ou le
  client suit le mauvais livreur, et la course est réattribuée à la main. Pas
  de double débit : le paiement est prélevé une seule fois, à la commande, avant
  que la mission existe (APP-4).

**APP-9, un format de message change et casse un autre service : 2×2**
- Cas : un développeur renomme le champ du montant dans `InitiatePayment`
  (`amount` devient `totalAmount`) et déploie la Saga ; Payment, pas encore mis
  à jour, cherche toujours `amount` et ne le trouve pas.
- Probabilité 2 : les formats évoluent avec les versions, trois personnes
  travaillent sur trois technologies et chaque service se déploie seul :
  oublier un consommateur est une erreur plausible, quelques fois. L'enveloppe
  porte `eventVersion`, mais le contrôle de cette version est le mécanisme que
  le test vérifie : il ne baisse pas la cote.
- Impact 2 : la casse se voit dès les premières commandes après le
  déploiement ; leurs messages vont dans la file des messages non traitables
  (APP-13), le service revient à sa version précédente, puis les messages sont
  rejoués. Un montant lu à 0 sans erreur donnerait 3, mais c'est le pire cas.

**APP-10, commander au clavier ou avec un lecteur d'écran : 2×2**
- Cas : Malik est malvoyant et commande avec un lecteur d'écran. Le bouton
  « Ajouter au panier » est une icône sans texte, que le lecteur annonce
  seulement « bouton » ; ou la fenêtre de paiement s'ouvre sans que la touche
  Tab y entre. Il ne peut pas finir sa commande.
- Probabilité 2 : un vrai `<button>` ou un `<input>` avec son `<label>`
  marchent d'office au clavier et au lecteur d'écran ; une `<div>` cliquable,
  une icône sans texte ou une fenêtre qui ne gère pas le focus sont des
  erreurs courantes que rien ne signale. Peu de clients utilisent ces moyens :
  quelques fois.
- Impact 2 : un utilisateur bloqué, pas tous ; ni argent ni fuite. Ce n'est
  pas une simple gêne (1) : pour lui, le parcours est fermé.

**APP-15, messages reçus dans le désordre ou très en retard : 2×3**
- Cas : au pic, Delivery tourne sur deux pods. Le message qui crée la
  livraison de Léa échoue une première fois sur une erreur passagère et repart
  dans la file ; entre-temps, la commande est annulée et l'autre pod traite
  l'annulation. La création repasse ensuite : une mission `AVAILABLE` existe
  pour une commande annulée, et un livreur l'accepte. Côté GPS : la position de
  12:01:05, retardée par le réseau, arrive après celle de 12:01:10, et le
  livreur recule sur la carte.
- Probabilité 2 : RabbitMQ ne garde l'ordre que s'il y a un seul consommateur
  par file ; avec plusieurs, chaque message remis dans la file peut changer
  l'ordre. Le HPA et les nouvelles tentatives créent cette situation, mais il
  faut en plus qu'une annulation tombe dans ces quelques secondes : quelques
  fois.
- Impact 3 : le restaurant peut avoir préparé un plat pour rien, donc de
  l'argent perdu, et le client, débité dès la commande (D-23), doit être
  remboursé à la main. Le livreur qui recule sur la carte n'est qu'une gêne
  (1) : c'est le cas de l'annulation qui fixe la cote.
- Cas ajouté le 18/12 : la Saga attend le `PaymentAuthorized` de Camille, et le
  délai de l'étape (APP-14) expire juste quand la réponse arrive. Les deux
  traitements lisent le même état : l'un annule la commande, l'autre demande la
  création de la mission. Camille apprend que sa commande est annulée, alors
  qu'elle est débitée et qu'un livreur apporte le repas. Le cas existe même avec
  un seul pod de la Saga, car le minuteur et la lecture des messages tournent en
  parallèle (`DÉDUIT`). C'est le même défaut que les autres cas d'APP-15 (un
  événement traité alors que l'état a changé) : il garde leur cote, et le test
  lance les deux traitements en même temps.

**AUTH-4, jeton ou donnée sensible écrits dans les logs : 2×3**
- Cas : pour comprendre un 401, un développeur ajoute dans la gateway un log
  qui écrit tous les en-têtes de la requête, dont `Authorization: Bearer eyJ…`,
  y compris celui d'un `ADMIN` ; ou Order écrit tout le corps d'une commande,
  avec l'adresse et le téléphone de Léa. Le log reste après la mise au point.
- Probabilité 2 : aucun framework n'empêche un log écrit par nous ; un log de
  débogage qui écrit tous les en-têtes ou tout le corps est une erreur
  plausible, surtout pendant la mise au point de l'authentification : quelques
  fois.
- Impact 3 : choix de l'équipe. Un jeton `ADMIN` lu dans les logs donne, jusqu'à
  son expiration, les actions d'administration à qui le lit. Les logs restent
  dans le cluster et la durée du jeton est courte (réglage `Access Token
  Lifespan` de Keycloak), ce qui aurait plutôt donné 2 pour un jeton de client.

**ISOL-3, un service reçoit les secrets d'un autre : 2×2**
- Cas : pour aller vite, un seul Secret Kubernetes `goodfood-secrets` regroupe
  la clé Stripe, les mots de passe des bases et la clé Mailjet, et le chart
  commun le charge en entier dans les variables d'environnement de tous les
  pods. Catalog porte la clé secrète Stripe sans jamais s'en servir.
- Probabilité 2 : Kubernetes ne donne à un pod que les Secrets que son
  manifeste nomme ; le risque vient donc de nos charts. Chaque chart de service
  et chaque secret ajouté est une occasion de se tromper : quelques fois.
- Dilemme noté à la revue : cette probabilité dépend surtout de la conception
  des charts, pas encore faite, ce qui pousserait vers 1 (ISOL-1, une erreur de
  chart, est coté 1). Elle reste à 2 : séparer les secrets par service est le
  mécanisme que le test vérifie, et la méthode du §3 ne baisse pas la cote pour
  lui (comme la clé d'idempotence d'APP-1) ; une estimation difficile ne fait
  pas un risque rare. À revoir quand les charts existent, comme AUTH-1 pour le
  framework.
- Impact 2 : seul, le secret en trop ne fait rien ; il sert après une deuxième
  faille (Catalog compromis, ou ses variables d'environnement affichées dans un
  log de plantage). On sépare les Secrets et on change la clé. Si la clé Stripe
  fuyait ainsi, l'impact monterait à 3.

**ISOL-4, un service en panne ou surchargé entraîne les autres : 2×2**
- Cas : un vendredi midi, la base de Catalog ralentit (une requête mal
  indexée) et Catalog répond en 10 s. Les requêtes vers les menus
  s'accumulent dans la gateway jusqu'à la remplir ; les routes de commande et
  du livreur, qui n'ont pas besoin de Catalog, échouent aussi. Ou Catalog
  grossit en mémoire sans limite, et le pod voisin de la Saga est tué pour en
  libérer.
- Probabilité 2 : Kubernetes ne pose aucune limite de mémoire d'office ; les
  limites sont le mécanisme que le test vérifie. Un service qui ralentit au pic
  arrivera quelques fois, comme le pod qui redémarre d'ISOL-5.
- Impact 2 : le plus souvent un ralentissement en chaîne pendant le pic, du
  même ordre qu'APP-6 ; un pod tué est relancé, et les messages attendent dans
  RabbitMQ. La Saga ou Order tués au pic donneraient 3, comme la gateway
  d'ISOL-5.
- Les réplicas ne suppriment pas ce risque : ceux de la gateway attendent tous
  ensemble le même service lent, et le HPA ajoute des pods à Catalog, pas à sa
  base, que tous ces pods attendent. Ce qui protège : un délai court sur les
  appels, un plafond d'appels simultanés par service, et les limites de
  mémoire.

**RES-2, CORS ouvert à toutes les origines : 2×1**
- Cas : pendant le développement, l'app web sur `localhost:5173` est bloquée
  par le navigateur quand elle appelle la gateway ; pour débloquer, quelqu'un
  met `allowedOrigins: "*"`, et ce réglage part en service. Léa visite un site
  piégé qui fait appeler l'API GoodFood par son navigateur.
- Probabilité 2 : le navigateur bloque d'office les appels venus d'une autre
  origine tant que la gateway ne les autorise pas ; le risque vient d'un
  raccourci pris pour débloquer le développement : quelques fois.
- Impact 1 : le site piégé n'a pas le jeton de Léa. Avec le client web
  public/PKCE du cadrage, notre app garde le jeton et l'ajoute elle-même dans
  l'en-tête `Authorization` ; le navigateur ne l'ajoute pas pour un autre site.
  Sans jeton, les routes protégées répondent 401 ; le site ne lit que les
  menus, déjà publics. Une connexion par cookie, avec l'origine renvoyée telle
  quelle et `Access-Control-Allow-Credentials: true`, donnerait 3 : ce n'est pas
  la conception prévue.

**RES-4, faille web classique sur la gateway : 1×3**
- Cas : Order trie les commandes d'un client selon un paramètre `?tri=date`,
  recopié tel quel dans la requête SQL ; un `?tri=` piégé passe par la gateway
  et lit la table des clients. Ou la gateway répond sans ses en-têtes de
  sécurité.
- Probabilité 1 : les ORM passent les valeurs en requêtes préparées d'office ;
  seule une requête écrite à la main, ou un tri dynamique (une colonne de tri
  ne se passe pas en paramètre), y échappe. Spring Security ajoute d'office les
  en-têtes de sécurité, si la gateway valide les JWT avec lui.
- Impact 3 : une injection réussie lit les adresses et les téléphones des
  clients : une fuite. Les en-têtes manquants seuls vaudraient 1×1 : la gateway
  renvoie du JSON, et ces en-têtes protègent surtout des pages HTML.
- Tests (décision du 18/12) : deux tests d'intégration bloquent la PR sur les
  points connus, le `?tri=` piégé refusé et les en-têtes de la gateway. Après
  déploiement, le scan d'API ZAP essaie l'injection sur chaque paramètre
  déclaré dans les contrats OpenAPI, même ceux qu'aucun test ne vise. Il
  remplace le scan de base prévu d'abord : celui-ci est passif, il lit les
  réponses à des requêtes normales mais n'envoie aucune valeur piégée, et ne
  trouve donc pas d'injection (note `docs/recherches/test-strategy.md`).
- Limite acceptée : un paramètre absent des contrats n'est vu ni par le scan
  ni par un test écrit d'avance.

**DEV-4, réglages du dépôt affaiblis sur la recette : 1×1**
- Cas : un vendredi soir, quelqu'un pousse un correctif directement sur `dev`
  pour gagner du temps, sans PR et sans attendre `ci-gate` ; le build casse et
  la recette du lundi part d'un `dev` rouge.
- Probabilité 1 : choix de l'équipe. Chacun sait qu'on passe par une PR ; on a
  hésité avec 2, parce qu'on fait un peu moins attention avec la recette
  qu'avec `main`.
- Impact 1 : en recette, aucune commande ni aucun utilisateur n'est touché ;
  on répare par un revert. Le cas de `main`, la version rendue, est coté à part
  (DEV-6) : à la revue, le risque d'origine mêlait les deux et prenait la cote
  du plus grave.

**DEV-6, réglages du dépôt affaiblis sur `main`, la version rendue : 1×3**
- Cas : le 7 janvier au soir, quelqu'un pousse un correctif directement sur
  `main`, sans PR. `cd.yml` publie les images à chaque push sur `main`, sans
  attendre `ci-gate`, et le 8 la version rendue et montrée au jury est cassée.
  Ou un workflow avec un jeton en écriture pousse lui-même sur `main`.
- Le POC n'a pas de prod (§9) ; le risque reste parce que le cadrage demande
  `main` protégée (GF-26). Il se juge sur la durée du projet, comme les autres
  risques DEV (décision du 18/12).
- Probabilité 1 : choix de l'équipe. Tout développeur, même junior, sait qu'il
  faut faire attention à `main`. Mesure notée à la revue : 8 des 9 commits de
  `main` y sont arrivés sans PR, tous le 10/09 au lancement du dépôt, aucun
  depuis. Les permissions des workflows sont en lecture
  (`default_workflow_permissions: read`, `contents: read` dans chaque
  workflow), mais c'est un mécanisme que le test vérifie : elles ne baissent
  pas la cote.
- Impact 3 : une version rendue cassée met toute la démonstration en panne
  devant le jury (« parcours en panne pour tous » de l'échelle).

**DEV-5, une mise à jour casse la recette : 2×1**
- Cas : Order ajoute une colonne obligatoire, sans valeur par défaut. Sur un
  Minikube vierge, la table est vide et tout passe. Sur la recette, qui garde
  ses commandes d'une version à l'autre, PostgreSQL refuse l'ajout (« the
  default value must satisfy the given constraints, or the ADD will fail »,
  doc PostgreSQL, ALTER TABLE) et le nouveau pod d'Order ne démarre pas.
- Probabilité 2 : les schémas de cinq services changent à chaque sprint ; une
  migration qui passe sur une table vide et casse sur une table remplie est une
  erreur de code plausible.
- Impact 1 : la recette ne sert qu'à l'équipe, aucun client n'est touché. On
  corrige la migration, ou au pire on réinitialise les données de démonstration
  par le script prévu (GF-72). Le cas de la prod, ancien DEV-7, est sorti du
  POC le 18/12 (§9).

**OBS-2, pod malade qui reçoit encore du trafic, ou métriques absentes pendant la démonstration : 2×2**
- Cas : un vendredi midi, un des deux pods d'Order se bloque : toutes ses
  connexions à la base sont prises. Le processus tourne toujours, mais chaque
  requête attend puis échoue, et Kubernetes continue de lui envoyer la moitié
  des commandes.
- Probabilité 2 : sans sonde, « the kubelet always considers the result as
  Success » (doc Kubernetes, Probes) : le pod reste dans le Service, et
  Kubernetes ne relance d'office qu'un processus qui s'arrête. Les sondes sont
  le mécanisme que le test vérifie : elles ne baissent pas la cote. Un pod
  bloqué mais vivant arrivera quelques fois.
- Impact 2 : la commande n'est pas créée, personne n'est débité ; le client
  réessaie et tombe souvent sur l'autre pod. On répare en relançant le pod. Un
  service à un seul pod (le HPA ne vise que la gateway et Catalog) donnerait 3 :
  sans sonde de vie, son étape s'arrête jusqu'à ce que quelqu'un le voie.
- Métriques absentes pendant la démonstration : 2×1 si on les cotait seules.
  Chacun des cinq services expose ses métriques lui-même, et leur absence gêne
  la soutenance sans toucher de client.

**OBS-3, impossible de suivre une commande d'un service à l'autre : 2×1**
- Cas : la commande de Léa reste bloquée. On cherche pourquoi dans les logs
  d'Order, de la Saga et de Payment, mais Payment n'a pas recopié le
  `correlationId` du message dans ses logs ; en plein pic, on ne sait pas
  laquelle des centaines de lignes « paiement refusé » est la sienne.
- Probabilité 2 : l'enveloppe porte le `correlationId`, mais sa recopie dans
  les logs et dans chaque message émis est du code à écrire dans cinq services,
  en trois technologies : c'est le mécanisme que le test vérifie. L'oublier à
  un endroit est une erreur plausible, et le besoin (un incident à comprendre)
  arrivera quelques fois.
- Impact 1 : ne pas pouvoir suivre la commande ne touche aucun client en soi ;
  cela ralentit la réparation d'un autre incident, dont le tort se cote avec
  son propre risque. L'enveloppe porte aussi l'`orderId`
  ([architecture](architecture-technique.md)) : un log qui l'affiche permet de
  suivre la commande même sans `correlationId`.
