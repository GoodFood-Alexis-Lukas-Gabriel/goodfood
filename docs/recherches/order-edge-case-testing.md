# Cas limites d'une commande : ce que testent les plateformes et les petites équipes

## Question

Date : 2026-12-16. Que testent les plateformes de livraison (Uber en tête), l'e-commerce, le paiement et les petites équipes sur les cas limites d'une commande : article devenu indisponible ou prix changé pendant qu'un client commande depuis une page non rafraîchie, double clic, paiement répété ou refusé, deux livreurs sur la même course, message en double, panne d'un service ? À quel niveau, et quels risques une petite équipe accepte-t-elle ? Sert à agrandir la stratégie de tests (GF-73) au-delà du cours (`test-strategy.md`). Recherche `scout` en 10 angles : Uber, autres plateformes de livraison, e-commerce et billetterie, paiement, métiers physiques, recherche, solution la plus simple, retours d'échec, normes, critiques.

## Réponse

### Ce qui ressort
- **Personne ne publie à quel niveau tester un cas limite.** Aucune source lue (Uber, DoorDash, Deliveroo, Delivery Hero, Glovo, Wolt, Just Eat, Instacart, e-commerce) ne dit si la double commande, la double prise en charge d'une course ou un menu périmé se testent en unitaire, en intégration ou de bout en bout. Le placement dans la CI est à justifier par l'équipe, à partir de ses risques.
- **Uber** : la pyramide « n'a pas marché » pour eux ; ils testent de bout en bout avant la fusion, et un test qui réussit moins de 90 % du temps cesse de bloquer (quarantaine, sauf parcours essentiels). Jusqu'à 30 % des incidents viennent d'un changement de configuration. Les opérations d'argent reposent sur des identifiants déterministes et des identifiants déjà traités enregistrés. Rien de publié sur la double attribution d'une course ni sur le prix périmé.
- **Autres plateformes** : Deliveroo a un seul parcours de commande de bout en bout (12 étapes, environ 16 s), et une suite ramenée d'environ 5 à 2 minutes. Wolt fait un seul test de bout en bout sur le chemin nominal, plus seulement si le risque est élevé. Delivery Hero lance des tests de contrat sur chaque PR : environ 5 % des incidents de 2023-2024 venaient d'un changement de format. DoorDash injecte des pannes (Filibuster) ; sa panne du 12 mai 2022 vient de nouvelles tentatives qui amplifient une lenteur de base.
- **Donnée périmée (le cas de la page non rafraîchie)** : en e-commerce, le serveur recalcule le prix depuis le catalogue au passage en caisse et compare. Prix plus haut : refus ; plus bas : selon réglage ; égal : on continue (Broadleaf). Deux autres politiques existent : mettre à jour sans bloquer (Omnium), ou demander au client (Conga). En restauration, retirer un plat (« 86 ») se propage en quelques minutes et n'empêche pas une commande programmée (Toast). Instacart accepte que l'affichage soit parfois faux.
- **Concurrence** : mise à jour conditionnelle en base (« prendre la course seulement si elle est encore disponible »), avec un contrôle d'unicité en base comme dernier garde-fou. Le test minimal décrit : N requêtes simultanées sur une seule ressource, résultat attendu « 1 succès, N-1 échecs », contre une vraie base.
- **Paiement** : clé d'idempotence (Stripe, Square, Airbnb). Une erreur 500 laisse l'issue indéterminée : il ne faut pas relancer avec une clé neuve avant de connaître le résultat. Airbnb sépare les erreurs réessayables des autres ; un mauvais classement produit soit un double paiement, soit un échec sans fin. Les cartes de test de Stripe simulent les refus, mais un Mock doit reproduire ces cas lui-même. Le mode test de Stripe déconseille les tests de charge.
- **Messages** : acquitter un message seulement après l'écriture durable, et tester l'arrêt brutal du consommateur à chaque étape (récit d'un praticien, `NON VÉRIFIÉ`). Avec la livraison « au moins une fois », la déduplication reste nécessaire.
- **Petites équipes** : formes simples citées par des praticiens (avis, pas des mesures) :
  - un smoke test du parcours principal ;
  - des tests d'intégration sur l'API avec une vraie base ;
  - un test de concurrence minimal ;
  - pas de tests de contrat si une seule équipe tient tous les services ;
  - au moins tester le contrôle d'accès.

  Aucun retour d'expérience ne porte sur une équipe de 3 qui livre des microservices à messages.

### Cas limites relevés, les plus proches du POC
Le compte rendu complet en liste 71 ; ceux-ci touchent les services du POC.
- Catalogue : produit devenu indisponible entre l'affichage et la validation ; prix plus haut, plus bas ou égal au moment de commander ; commande de N lignes dont 1 indisponible (montant final, remboursement exact).
- Livraison : deux livreurs acceptent la même course ; course annulée et assignée en même temps ; transition d'état invalide (course déjà prise).
- Paiement :
  - double clic, rafraîchissement ou deuxième onglet sur « payer » ;
  - paiement répété après un timeout dont la réponse a été perdue ;
  - nouvelle tentative avec un contenu différent ;
  - refus (fonds insuffisants, carte expirée, erreur de traitement) ;
  - réponse inconnue du prestataire lue à tort comme un succès (Uber Eats Inde) ;
  - double remboursement par deux messages de compensation.
- Messages : message en double ou relivré ; message acquitté avant l'écriture ; compensation de la Saga qui échoue ; changement de format d'un message lu par un autre service.
- Pannes : dépendance coupée à tour de rôle (erreur ou lenteur) ; le service dont tout dépend disparaît (pour nous Keycloak, `DÉDUIT`) ; nouvelles tentatives qui amplifient une panne.
- Accès : un client lit la commande d'un autre.

### Rapport aux décisions du POC (`DÉDUIT` par comparaison, rien n'est tranché)
- **Confirmé** :
  - la matrice par risque coté (ISTQB CTFL §5.2, CTAL-TM §1.3) ;
  - les renoncements justifiés (CTAL-TM : « Residual risks for untested components ») ;
  - la forme « honeycomb » avec de vraies dépendances (Spotify, Sridharan) ;
  - la couverture qui n'est pas une cible (Fowler) ;
  - l'idempotence par `eventId` et la contrainte en base ;
  - le test de concurrence à l'acceptation d'une mission ;
  - un seul test de bout en bout (Deliveroo, Wolt).
- **Nuancé** :
  - un environnement complet pour le bout en bout est jugé « fondamentalement la mauvaise approche » par Sridharan (une semaine pour deux services) ;
  - la pyramide reste défendue (Google 2015, Fowler, Wolt) ;
  - Fowler juge le débat sur la forme « moot ».
- **Sans équivalent trouvé** : les seuils de 2 et 5 minutes, le test de mutation, Sonar, le test d'un HPA, les tests propres à RabbitMQ, le mode test de Stripe sans Internet.
- **À examiner** : aucun critère des tickets ne fait revérifier le prix et la disponibilité par Order auprès de Catalog quand la commande est créée (GF-37 fige le prix, rien de plus). Le POC n'a pas de rôle restaurateur (GF-30) ; l'indisponibilité viendrait de l'`ADMIN` ou des données.

## Sources

Rapport complet (96 approches, 71 cas limites, 26 contradictions) gardé hors du dépôt, dans un dossier temporaire de la séance : ce qui sert est recopié ici. Sources principales, ouvertes par les chercheurs :
- Uber : https://www.uber.com/blog/shifting-e2e-testing-left ; https://www.uber.com/blog/simplifying-developer-testing-through-slate ; https://www.uber.com/blog/money-scale-strong-data/
- Plateformes : https://deliveroo.engineering/2017/03/28/hackday-and-the-17pound-soda.html ; https://careers.wolt.com/en/blog/tech/quality-assistance-in-practice ; https://tech.deliveryhero.com/how-contract-testing-helped-our-organization-to-prevent-production-incidents ; https://careersatdoordash.com/?p=7163 (Filibuster) ; https://careersatdoordash.com/?p=7352 (panne du 12 mai 2022)
- Données périmées et concurrence : https://developer.broadleafcommerce.com/services/cart-operation-services/checkout/stale-pricing-validation ; https://support.toasttab.com/en/article/86-an-Item ; https://encore.dev/articles/ecommerce-inventory-reservation-backend ; https://encore.dev/articles/last-mile-delivery-dispatch-backend ; https://shopify.engineering/scaling-inventory-reservations
- Paiement : https://docs.stripe.com/api/idempotent_requests ; https://docs.stripe.com/testing ; https://medium.com/airbnb-engineering/avoiding-double-payments-in-a-distributed-payments-system-2981f6b070bb ; https://docs.adyen.com/development-resources/testing/result-codes ; https://razorpay.com/docs/payments/payment-gateway/payment-status-recovery
- Messages et pannes : https://microservices.io/patterns/communication-style/idempotent-consumer.html ; https://blog.stackademic.com/the-queue-drained-to-zero-customer-orders-were-still-missing-648281154361 (`NON VÉRIFIÉ`) ; https://tech.deliveryhero.com/embracing-chaos-to-develop-resilience
- Formes et critiques : https://martinfowler.com/articles/2021-test-shapes.html ; https://martinfowler.com/bliki/TestCoverage.html ; https://engineering.atspotify.com/2018/1/testing-of-microservices ; https://copyconstruct.medium.com/testing-microservices-the-sane-way-9bb31d158c16 ; https://testing.googleblog.com/2015/04/just-say-no-to-more-end-to-end-tests.html
- Petites équipes : https://www.indiehackers.com/post/dont-write-tests-for-your-mvp-7d9da5ee98 (avis de praticiens)
- Normes : https://www.istqb.org/wp-content/uploads/2024/11/ISTQB_CTFL_Syllabus_v4.0.1.pdf ; https://www.istqb.org/wp-content/uploads/2024/11/ISTQB_CTAL-TM_Syllabus_v3.0_zKjKsaN.pdf

## Limites
- Beaucoup de pages ont été lues par un résumé automatique : revérifier une valeur ou une citation dans la source avant de la reprendre dans un rendu.
- Surtout des retours d'expérience et des avis de praticiens ; aucune étude ne mesure l'efficacité d'un niveau de test sur ces cas.
- Non lues : l'article de Just Eat Takeaway sur la charge et la page d'Instacart (redirigées) ; la page ISO 29119 sur iso.org (vide) ; le PDF « Testing at Uber » sur dpe.org (introuvable) ; l'article besthub sur une survente et le texte complet des normes 29119 (payants).
- Non cherchés : Swiggy et Zomato en direct, la livraison de colis, les taxis réglementés, le droit européen de la surréservation, ISO 25010 elle-même.

## Pourra resservir pour
GF-73 (matrice et renoncements), GF-37 et GF-38 (revalidation du prix et de la disponibilité à la commande), GF-39 et GF-43 (doublons, relivraison, reprise), GF-46 à GF-48 (cas du Mock de paiement), GF-51 et GF-55 (concurrence à l'acceptation), GF-76 (parcours complet), les questions du jury sur ce qui n'est pas testé. Voir aussi `test-strategy.md` (méthode du cours).
