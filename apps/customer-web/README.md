# customer-web

Le site où un client commande : connexion, restaurants, menu, panier, commande, suivi jusqu'à la livraison.
Stack : **Vite, React 19, TypeScript et React Router 8**, connexion par Keycloak avec `oidc-client-ts`
(décision D-56 du [livret Scrum](../../docs/livret-scrum.md)).

Point de départ visuel : les [maquettes du bloc 1](../../docs/mockups/README.md), avec leurs écarts avec le POC.

> **État** : le parcours client (GF-56), et le site dans Minikube (GF-57) : la gateway le sert sur
> `http://localhost:8080`, à la même adresse que l'API ([ouvrir GoodFood](../../infra/minikube/README.md#ouvrir-goodfood)).
> Pour le développer, il tourne sur un poste avec `npm run dev`. `npm test` joue le parcours de commande et contrôle
> l'accessibilité de ses pages, à chaque PR. Le même parcours est joué dans un vrai navigateur après chaque déploiement.

## Organisation

```text
customer-web/
├── package.json             dépendances et commandes (détecté par la CI)
├── .nvmrc                   version de Node, lue par la CI
├── env.example              modèle de configuration locale
├── Dockerfile               l'image : construite avec Node, servie par nginx
├── .dockerignore            les seuls fichiers qui servent à la construire
├── nginx.conf               ce que le navigateur garde, et ce que la page a le droit de charger
├── index.html               page unique, où React s'affiche
├── tests/                   le parcours dans un vrai navigateur (Playwright)
├── scripts/                 le dessin du fond de carte, à la main
└── src/
    ├── main.tsx             démarrage : routeur, connexion, panier
    ├── App.tsx              les pages et leurs adresses (à reporter dans la gateway)
    ├── config.ts            adresses de la gateway et de Keycloak
    ├── auth/                connexion Keycloak, pages protégées
    ├── api/                 appels à la gateway ; generated/ : types tirés des contrats
    ├── cart/                panier (règles dans cart.ts, état dans CartProvider)
    ├── orders/              la page de suivi : étapes, phrases, commande en cours, livrée ou annulée
    ├── delivery/            le livreur en direct : flux, carte, badge
    ├── pages/               une page par écran
    └── components/          en-tête, menu de profil, icônes, chargement, erreurs
```

Les tests de Vitest sont à côté du code qu'ils vérifient (`cart.test.ts` à côté de `cart.ts`). `tests/` ne contient que le
parcours dans un vrai navigateur. Il demande un GoodFood installé :
[comment le lancer](../../tests/end-to-end/README.md#le-parcours-par-les-écrans). Il cherche les textes des pages : en
changer un sans lui met la CD au rouge.

## Le parcours

| Étape (plan §2.7) | Page | Adresse |
|---|---|---|
| 1, 2. Connexion, jeton | `LoginPage`, puis Keycloak, puis `CallbackPage` | `/connexion` |
| 3. Restaurants | `RestaurantsPage` | `/` |
| 4. Menu | `MenuPage` | `/restaurants/:id` |
| 5. Panier | `CartPage` | `/panier` |
| 6, 7. Récapitulatif, adresse, création de la commande | `CheckoutPage` | `/commande` |
| 9, 10. Statut de la commande, livreur en direct | `OrderPage` | `/commandes/:id` |
| Commandes passées | `OrdersPage` | `/commandes` |

Toutes les pages, sauf la connexion, exigent une personne connectée (`RequireAuth`). Les erreurs et les chargements
(étape 11) ont chacun leur composant, `ErrorMessage` et `Loading`.

Ce que le site ne fait pas encore :

- **Choisir entre Stripe et le Mock** (étape 8) : Order ne propose pas ce choix (`PlaceOrderRequest` n'a pas de champ
  pour lui). Le plan ne le demande que « si le choix est exposé ».
- **Recevoir les changements de statut** : Order ne les pousse pas au navigateur. La page de suivi relit la commande
  toutes les 3 secondes, jusqu'à `DELIVERED` ou `CANCELLED`.

## Le livreur en direct

Dès que Delivery a une mission pour la commande, la page `/commandes/:id` ouvre son
[flux de suivi](../../services/delivery-service/README.md#temps-réel) (décision D-04) :

- **La carte** occupe la page tant que la commande est en cours (décision D-59). Le trajet est en pointillés jusqu'à la
  première position du livreur ; ensuite, la partie déjà faite est plus foncée. Son fond est une image du centre de Lille
  rangée dans le site : la page n'appelle aucun fournisseur de cartes (décision D-58).
- **Le badge** (décision D-49) : « En direct », en rouge ; puis « Hors direct », en gris, quand la dernière position a plus
  de 30 secondes. L'heure de cette position est toujours à côté. Aucun message d'erreur ne s'ajoute.
- **Quand le flux se ferme** (jeton expiré, panne, réseau perdu), le site relit la livraison et rouvre un flux 3 secondes
  plus tard.
- **Limite** : six pages de suivi ouvertes dans le même navigateur bloquent toutes les autres requêtes du site (DL-64).

Le livreur avance avec [son appli](../courier-mobile/README.md). Sans elle, une commande de Delivery
[fait avancer le livreur](../../services/delivery-service/README.md#trajet-de-démonstration).

Le trajet est écrit dans Delivery. S'il change, revoir le cadre et la partie à garder visible dans
`src/delivery/lilleMap.ts`, puis redessiner le fond (Internet requis) :

```bash
node scripts/draw-lille-streets.mjs
```

## Les images du site

- **Le logo** : celui des [maquettes](../../docs/mockups/README.md), redessiné en SVG. L'onglet n'en garde que les feuilles
  (`public/favicon.svg`).
- **Les fruits** des commandes livrées ou annulées : dessinés d'après l'écran de chargement du bloc 1. Une image par
  humeur, en grand et pour téléphone (`src/orders/fruits-*.svg`).
- **Les icônes** viennent de [Lucide](https://lucide.dev/). `Icon.tsx` recopie celles qui servent, avec leur
  [licence](src/components/LICENSE-lucide.txt) à côté, au lieu d'ajouter une dépendance.
- **Une image importée doit peser plus de 4 Ko.** En dessous, Vite l'écrit dans la page, et la règle de sécurité de
  `nginx.conf` la refuse. Une icône plus petite se met dans `Icon.tsx`.

## Ce que le site garde, et où

- **Le jeton** : en mémoire seulement, jamais dans `localStorage` ni `sessionStorage`, où un script injecté le
  trouverait. Il est renouvelé avant ses 5 minutes. Recharger la page le perd : la page de connexion revient, et un
  clic suffit, sans mot de passe, tant que la session Keycloak dure.
- **Le panier** : dans `localStorage`, pour survivre à un rechargement. Il ne contient que des plats, des prix et la clé
  de sa commande. Il est vidé à la déconnexion.
- **La commande** : la clé d'idempotence naît avec le panier et part avec lui. Renvoyer le panier après une erreur, même
  depuis une page quittée ou rechargée, réutilise la clé : Order ne crée pas de doublon. Si l'adresse ou les plats ont changé
  entre-temps, Order répond `409` avec la commande déjà créée, et le site y mène.

## Contrats

Les types des réponses de Catalog, d'Order et de Delivery sont générés depuis [`apis/openapi/`](../../apis/openapi/README.md),
qui fait foi, dans `src/api/generated/` : ne pas les modifier à la main.

```bash
npm run contracts         # régénérer les types après un changement de contrat
npm run contracts:check   # vérifier qu'ils sont à jour (lancé par npm run lint, donc par la CI)
```

Le générateur, `openapi-typescript`, exige TypeScript 5 alors que le site utilise TypeScript 7 : `npx` le lance à
part, à une version fixée, sans l'ajouter aux dépendances.

Le formulaire d'adresse lit les pays livrés et les longueurs permises dans
[`apis/events/address.v1.schema.json`](../../apis/events/address.v1.schema.json), importé tel quel. Le site a donc
besoin du dossier `apis/` pour se construire. Son image le reçoit à part, sous le nom `apis` ; à la main, depuis la
racine du dépôt :

```bash
docker build --build-context apis=apis apps/customer-web
```

Les statuts d'une commande ne sont pas dans le contrat d'Order : ils sont recopiés dans `src/orders/orderStatus.ts`
(dette DL-57 du livret).

## Commandes

Il faut [Node.js](https://nodejs.org/) dans la version de [`.nvmrc`](.nvmrc). Depuis ce dossier :

```bash
npm ci              # installer les dépendances, une fois
npm run lint        # oxlint, les types du parcours dans un navigateur, puis la vérification des types générés
npm test            # Vitest, sans navigateur ni serveur, et la couverture dans coverage/ (lue par Sonar)
npm run build       # vérification TypeScript, puis le site dans dist/
```

### Lancer le site

```bash
cp env.example .env.local    # une seule fois ; .env.local est ignoré par Git
npm run dev                  # http://localhost:5173
```

Il faut aussi, sur le poste : Keycloak et son realm `goodfood` sur le port 8080
([`infra/keycloak`](../../infra/keycloak/README.md)), la [gateway](../../gateway/spring-cloud-gateway/README.md) sur
8090, et les services qu'elle appelle, Catalog, Order et Delivery. Le port 5173 est imposé : hors de l'adresse de la gateway,
c'est le seul site que Keycloak (client `goodfood-web`) et la gateway (`WEB_ORIGIN`) acceptent.

Avec GoodFood installé dans Minikube, la gateway et Keycloak répondent tous les deux sur `http://localhost:8080`, et le
site y est déjà. Pour développer contre ce GoodFood-là, mettre cette adresse dans `VITE_GATEWAY_URL`, et garder
`VITE_OIDC_AUTHORITY`.

Les variables `VITE_*` sont facultatives. Sans elles, le site appelle l'adresse qui le sert : c'est ce que fait l'image,
et la même marche donc partout. En développement, `npm run dev` ne prévient pas si `VITE_GATEWAY_URL` manque : le site
s'appelle lui-même, sur 5173, et rien ne répond comme prévu.

Vite écrit ces variables dans le code livré : elles ne doivent rien contenir de secret.
