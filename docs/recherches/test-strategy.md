# Stratégie de tests : décider ce qu'on teste et ce qu'on laisse (cours)

## Question

Date : 2026-12-16. Que donne le cours « Stratégie de tests » du bloc 3 pour décider le périmètre qu'on teste et qu'on sécurise, et ce qu'on laisse (risque accepté), avec une justification ? Sert la stratégie de tests (GF-73, `docs/qualite-exploitation.md` §2).

## Réponse

### Ce que le cours enseigne (résumé)
Cas fil rouge : TicketRush, 35 tests unitaires verts et une CI verte, mais 229 réservations pour 200 places sous charge (diapos 2-3). Une stratégie, ce sont des risques cotés, des choix justifiés par ces risques et par les contraintes, et « des risques assumés : ce qu'on ne teste pas, et pourquoi » (diapo 4). Ce n'est ni une liste d'outils, ni « 80 % de couverture », ni « on teste tout ».

### Ce qui sert à décider (pistes, pas des décisions)
1. **Matrice, une ligne par risque** (diapo 22, `trame.html` §2) : risque, probabilité × impact (1 à 3 chacun), caractéristique ISO 25010, type de test, niveau, doublure ou vraie dépendance, moment dans la CI. 5 à 10 risques. Un test sans risque n'a pas de ligne ; un risque sans test va dans les renoncements. Le cours ne donne **aucun seuil** : à fixer par l'équipe. Questions pour trouver les risques : où le système touche l'extérieur, ce qui se passe quand beaucoup veulent la même ressource, ce qui coûte de l'argent ou un appel au support (diapo 22).
2. **Renoncements** (diapo 20, `trame.html` §10 « Ce qu'on ne teste pas, et pourquoi ») : 2 ou 3 choses non testées, chacune avec sa raison. Exemples du TP (`notes.md`, `docs/double-reservation.md` §7) : texte des messages d'erreur (fragile, ne protège pas de règle métier), frontière que le métier n'a pas tranchée. Forme vue : ce qu'on laisse, pourquoi, ce qui ferait y revenir.
3. **Niveau et doublure** (diapos 18, 19, 33) : microservices, donc forme « honeycomb » (chaque service testé avec ses vraies dépendances). Un défaut qui vit dans la dépendance (concurrence, contrainte SQL, idempotence, plusieurs instances) ne se voit qu'avec la vraie dépendance en conteneur. « Choisir une doublure, c'est choisir ce qu'on accepte de ne pas voir. » Si on simule (paiement), on vérifie le contrat d'API à part.
4. **Étages de CI** (diapos 37-39, `ci.yml` du TP) : unitaires à chaque push en moins de 2 min, bloquant ; intégration avec base en conteneur en moins de 5 min, bloquant ; mutation la nuit, non bloquante. « Un test qui ne bloque pas la fusion ne protège de rien. Un pipeline trop long finit par être contourné. » Un test de concurrence instable « est pire qu'aucun test » (diapo 33).
5. **Indicateurs** (`trame.html` §9) : score de mutation, taux de tests instables, durée du pipeline, défauts échappés ; la couverture est suivie, ce n'est pas une cible. Une suite qui couvre toutes les branches n'a qu'un score de mutation de 56 % (diapo 36).
6. **Contrôle de la justification** : « Une stratégie qui resterait la même avec n'importe quelle carte n'a pas tenu compte de la vôtre » (diapo 21) ; revue croisée par 4 rôles : RSSI, PO, SRE, support client (diapo 25).
7. **Attributs de qualité** (diapo 17) : la norme ISO/IEC 25010:2023, chaque caractéristique avec sa question et ses types de test. Adéquation fonctionnelle (unitaires, fonctionnels, acceptation, non-régression) ; efficacité de performance (charge, stress, endurance) ; fiabilité (résilience, injection de pannes) ; sécurité (SAST, DAST, tests d'autorisation) ; compatibilité (intégration, contrats d'API) ; capacité d'interaction (tests utilisateurs, accessibilité) ; maintenabilité (tests rapides et fiables, mutation, analyse statique) ; flexibilité et sûreté (tests de déploiement, sûreté des systèmes critiques). « C'est ce vocabulaire qu'on attend dans vos stratégies » (2023 : « utilisabilité » devient « capacité d'interaction », la sûreté est ajoutée).
8. **Trame du rendu** (`trame.html`, « la même trame que vous utiliserez, seuls, pour Good Food ») : 2 à 3 pages, 10 sections : contexte et périmètre, risques majeurs, forme, types et niveaux, doublures et environnements, données de test, outillage, intégration CI/CD (étages, durée cible, ce qui bloque, ce qui tourne la nuit, avec un schéma), indicateurs, ce qu'on ne teste pas. En annexe, un plan de test de version (critères d'entrée et de sortie, gestion des anomalies).

### Rejoué sur GoodFood (`DÉDUIT`, cotes non mesurées)
- Message RabbitMQ rejoué ou en double (3 × 3) : à tester en intégration avec PostgreSQL et RabbitMQ en conteneur, bloquant.
- Double commande ou double paiement (3 × 3) : à tester (clé d'idempotence et contrainte en base) ; Stripe reste une doublure (Mock et mode Test) et son contrat se vérifie à part.
- Client débité sans commande validée (2 × 3) : un seul test E2E sur le parcours critique (le « test de parcours complet » de `docs/qualite-exploitation.md` §1).
- JWT d'un autre rôle ou ressource d'un autre client (2 × 3) : tests d'autorisation par service (diapo 17, ligne Sécurité), bloquants.
- Pic de charge (2 × 2) : démonstration k6 ou équivalent, non bloquante ; le seuil de 500 ms vient de TicketRush, pas de GoodFood.
- Candidats aux renoncements : Notification (bonus, déjà non bloquante d'après R-04), textes d'erreur et détails d'interface.

### Écarts avec `docs/` (relevés par lecture de passages, `DÉDUIT`)
- GF-73 liste des types de test, pas des risques cotés ; R-01 à R-09 du livret sont des risques de livraison.
- Aucune section « ce qu'on ne teste pas ». Les exclus de `docs/cadrage-poc.md` §4 sont un hors périmètre fonctionnel : autre liste. Pour garder une source unique, les renoncements pourraient renvoyer à « Dettes et limites acceptées » du livret plutôt que faire une 3ᵉ liste.
- « Critères bloquants fixés » (GF-73) sans règle de choix ; aucun test d'idempotence ni d'autorisation dans §2 (l'idempotence n'est qu'en §3, résilience).

### Protections d'office des frameworks (pour coter le risque brut, 17/12)
- Django REST Framework : sans réglage, `DEFAULT_PERMISSION_CLASSES` vaut `AllowAny`, qui laisse passer une requête authentifiée ou non. Une vue sans permission est donc ouverte par défaut. Source : doc DRF via Context7 (`/encode/django-rest-framework`, `docs/api-guide/permissions.md` et `settings.md`).
- Keycloak : un compte créé ou inscrit reçoit seulement les rôles par défaut du realm, rangés dans le rôle composite `default-roles-<realm>` (réglé dans Realm settings, onglet User registration) ; les rôles des groupes et des composites s'ajoutent au jeton. Source : doc Keycloak via Context7 (`/websites/keycloak`, `server_admin`, notes de version 13.0.0).
- Kubernetes : un Service sans `type` est en `ClusterIP`, joignable seulement depuis le cluster ; l'exposer demande `NodePort`, `LoadBalancer`, un Ingress ou une Gateway. Source : doc Kubernetes via Context7 (`/websites/kubernetes_io`, `concepts/services-networking/service`). Valeurs par défaut des charts RabbitMQ et Keycloak : non vérifiées.
- Spring Security et ASP.NET Core : comportement par défaut non vérifié ici.

### Les trois scans tout faits de ZAP (pour RES-4, 18/12)
- Scan de base (`zap-baseline.py`) : il parcourt la cible une minute (spider), puis lit les réponses reçues (scan passif). Il envoie donc des requêtes normales et repère, par exemple, un en-tête de sécurité manquant, mais il « doesn't perform any actual 'attacks' ». Il est fait pour la CI.
- Scan complet (`zap-full-scan.py`) : parcours puis scan actif, qui « does perform actual 'attacks' » et peut durer longtemps.
- Scan d'API (`zap-api-scan.py`) : il importe un contrat OpenAPI, SOAP ou GraphQL, puis lance un scan actif réglé pour les API (pas de recherche de XSS) sur les URL du contrat. Ses règles comptent l'injection SQL (dont PostgreSQL, règle 40022) et les en-têtes manquants (règle passive 10021). L'option `-S` saute le scan actif.
- Source : doc ZAP via Context7 (`/websites/zaproxy`, pages `docker/about`, `docker/baseline-scan`, `docker/full-scan`, `docker/api-scan`).
- `DÉDUIT` : le parcours suit les liens des pages ; une API qui renvoie du JSON n'en a pas, donc le scan de base ne voit guère que les URL qu'on lui donne.
- Le scan d'API dépend des contrats OpenAPI, que le cadrage demande déjà (GF-1102 : « chaque API exposée a son contrat OpenAPI sous `apis/openapi/` »). Le 18/12, `apis/openapi/` ne contient qu'un README.
- Prix et usage : ZAP est « free, open-source » (guide de démarrage 2.17). Depuis le 24/09/2024 il s'appelle « ZAP by Checkmarx », mais il reste piloté par son équipe, open source et sous licence Apache v2 (blog ZAP de ce jour). Il tourne en local, dans une image Docker (`ghcr.io/zaproxy/zaproxy:stable`), sans compte ni quota du côté de ZAP. Des actions GitHub officielles emballent les trois scans. Source : Context7 (`/zaproxy/zaproxy-website`, `/websites/zaproxy`, page `docker/about`).
- Jeton : la variable `ZAP_AUTH_HEADER_VALUE`, posée avant le démarrage, ajoute un en-tête (`Authorization` par défaut) à toutes les requêtes de ZAP, scan actif compris. Source : `/websites/zaproxy`, pages `getting-further/authentication/handling-auth-yourself` et `desktop/start/features/authentication`. Ce que le rapport garde des requêtes, donc du jeton : non vérifié.

### Ce que les consignes changent
Consignes du bloc 3, §2 : « Il ne vous est pas demandé de présenter les outils et frameworks permettant de les mettre en œuvre. » La trame du cours (§7) demande de justifier les outils : pour le rendu, les consignes priment. La grille n'a pas de critère « risques acceptés » ; le plus proche : « Les différents types de tests sont correctement positionnés dans le pipeline CI/CD proposé. Leur présentation met en avant la validation des exigences de qualité logicielle de l'application. »

## Sources
Cours (relatifs au dossier de cours) :
- `BLOC_3/Cours/strategie-de-test/Slides.pdf` (47 pages, texte lu en entier ; numéros = pied de page).
- `BLOC_3/Cours/strategie-de-test/ticketrush/` : `docs/*.html` (contexte, matin, trame, lab-1, lab-2, ci, fiche-memo), `docs/double-reservation.md`, `notes.md`, `README.md`, `.github/workflows/ci.yml`, `k6/*.js` (seuils), noms des tests d'intégration.

Dépôt : `docs/qualite-exploitation.md` §1 à §3, `docs/cadrage-poc.md` §4, §7.14, §7.18, `docs/livret-scrum.md` §7, §7 bis, §8 ; `docs/consigne/` (consignes §2, chaînes de la grille). Citations de la diapo 37, de la trame §10 et des consignes §2 revérifiées dans les sources le 2026-12-16.

## Limites
- Images des diapos non lues (schémas pyramide, trophée, honeycomb) ; code du TP lu en partie ; rien n'a été exécuté.
- Les chiffres du cours ne sont pas rejoués (`notes.md` donne 58,33 % et 83,33 % là où la diapo dit 56 % et 87,5 %).
- Workflows `.github/workflows/` et code des services non lus : les tests qui existent déjà ne sont pas connus. Poids de la grille non lus.
- Le cours ne traite pas : contrats de messages asynchrones (Pact cité en une ligne), tests web et mobile, Keycloak, résilience Kubernetes, dimensionnement du HPA.

## Pourra resservir pour
GF-73 (stratégie de tests), GF-74 (Sonar : ce qui bloque), GF-76 (parcours complet), la politique de sécurité (tests d'autorisation), le registre « Dettes et limites acceptées », les questions du jury sur ce qui n'est pas testé. Voir aussi `risk-management.md` (échelle F/M/É compatible avec 1-3) et `devsecops.md` (SAST, DAST).
