# Maquettes du web et du mobile

Maquettes faites au bloc 1 (janvier 2026), reprises telles quelles pour servir de point de départ visuel : couleurs, disposition, enchaînement des écrans. Elles ne disent pas ce que le POC doit faire : pour ça, le [plan de réalisation](../plan-realisation.md) (§2.7 pour le web, §2.8 pour le mobile) fait foi.

| Application | Format | Tickets |
|---|---|---|
| [Web client](customer-web/) | 8 images PNG, textes en anglais. Une version HTML est citée dans les tickets, mais n'a pas été retrouvée (recherche du 23/12/2026) | GF-56, GF-57 |
| [Mobile livreur](courier-mobile/) | 10 écrans HTML cliquables, textes en français | GF-59, GF-60 |

## Ouvrir les maquettes

- **Web** : ouvrir les images, numérotées dans l'ordre du parcours.
- **Mobile** : ouvrir `courier-mobile/index.html` dans un navigateur, depuis un clone du dépôt (GitHub n'affiche que le code). La page donne les 10 écrans. Les polices Poppins et Nunito viennent de Google Fonts : sans Internet, une autre police les remplace.

Les couleurs, les ombres et les arrondis de l'appli livreur sont dans [style.css](courier-mobile/css/style.css), et le logo dans [logo.png](courier-mobile/logo.png).

## Web client : quel écran pour quelle étape

| Écran | Étape du plan (§2.7) | Écart avec le POC |
|---|---|---|
| [Accueil](customer-web/01-home.png) | Aucune | Les catégories, la recherche et les promotions sont absentes du plan |
| [Liste des restaurants](customer-web/02-restaurant-list.png), et sa [variante avec une promotion](customer-web/03-restaurant-list-with-promotion.png) | 3 | Les notes, les filtres et le tri sont absents du plan |
| [Menu d'un restaurant](customer-web/04-restaurant-menu.png) | 4 | Les avis sont absents du plan |
| [Panier](customer-web/05-cart.png) | 5 | Les prix sont en dollars, alors que les autres écrans sont en euros |
| [Paiement](customer-web/06-checkout.png) | 6 à 8 | Il montre une carte enregistrée et un portefeuille. Le POC propose Stripe Sandbox ou le Mock, et n'enregistre jamais de numéro de carte |
| [Suivi de la commande](customer-web/07-order-tracking.png) | 9 et 10 | L'étape « Preparing » n'existe pas : Preparation Service est [exclu du POC](../cadrage-poc.md#4-éléments-exclus-du-poc) |
| [Réclamation](customer-web/08-complaint.png) | Aucune | Complaint Service est [exclu du POC](../cadrage-poc.md#4-éléments-exclus-du-poc) |

Sans maquette, à concevoir : la connexion (étape 1), les erreurs et les chargements (étape 11), et l'annulation d'une commande quand le paiement est refusé.

## Mobile livreur : ce qui diffère du POC

- **Missions disponibles** (étape 3 du plan, §2.8) : la maquette propose une seule course à la fois (`04-new-course.html`), pas une liste.
- **Perte de connexion** (étape 11) : aucun écran.
- **Absents du plan** : les gains, l'historique, la signature ou le code du client, le signalement d'un problème.
- **Connexion** : l'adresse et le mot de passe affichés sont inventés. Dans le POC, c'est Keycloak qui gère les identités.
- **HTML** : il sert à regarder et à cliquer. L'application est en React Native, qui n'affiche pas ces pages : les écrans sont à réécrire.
