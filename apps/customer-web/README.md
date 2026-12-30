# customer-web

Le site où un client commande : connexion, restaurants, menu, panier, commande, suivi jusqu'à la livraison.
Stack : **Vite, React 19, TypeScript et React Router 8**, connexion par Keycloak avec `oidc-client-ts`
(décision D-56 du [livret Scrum](../../docs/livret-scrum.md)).

Point de départ visuel : les [maquettes du bloc 1](../../docs/mockups/README.md), avec leurs écarts avec le POC.

> **État** : le parcours client (GF-56). Le site n'appelle que la gateway ; il tourne sur un poste avec `npm run dev`.
> `npm test` joue le parcours de commande et contrôle l'accessibilité de ses pages, à chaque PR (GF-57). L'image, le chart
> Helm et le même parcours dans un vrai navigateur viennent aussi avec GF-57.

## Organisation

```text
customer-web/
├── package.json             dépendances et commandes (détecté par la CI)
├── .nvmrc                   version de Node, lue par la CI
├── env.example              modèle de configuration locale
├── index.html               page unique, où React s'affiche
└── src/
    ├── main.tsx             démarrage : routeur, connexion, panier
    ├── App.tsx              les pages et leurs adresses
    ├── config.ts            adresses de la gateway et de Keycloak
    ├── auth/                connexion Keycloak, pages protégées
    ├── api/                 appels à la gateway ; generated/ : types tirés des contrats
    ├── cart/                panier (règles dans cart.ts, état dans CartProvider)
    ├── orders/              statuts d'une commande, suivi
    ├── pages/               une page par écran
    └── components/          en-tête, chargement, erreurs
```

Les tests sont à côté du code qu'ils vérifient (`cart.test.ts` à côté de `cart.ts`), comme le veut Vitest.

## Le parcours

| Étape (plan §2.7) | Page | Adresse |
|---|---|---|
| 1, 2. Connexion, jeton | `LoginPage`, puis Keycloak, puis `CallbackPage` | `/connexion` |
| 3. Restaurants | `RestaurantsPage` | `/` |
| 4. Menu | `MenuPage` | `/restaurants/:id` |
| 5. Panier | `CartPage` | `/panier` |
| 6, 7. Récapitulatif, adresse, création de la commande | `CheckoutPage` | `/commande` |
| 9, 10. Statut de la commande et de la livraison | `OrderPage` | `/commandes/:id` |
| Commandes passées | `OrdersPage` | `/commandes` |

Toutes les pages, sauf la connexion, exigent une personne connectée (`RequireAuth`). Les erreurs et les chargements
(étape 11) ont chacun leur composant, `ErrorMessage` et `Loading`.

Ce que le site ne fait pas encore :

- **Choisir entre Stripe et le Mock** (étape 8) : Order ne propose pas ce choix (`PlaceOrderRequest` n'a pas de champ
  pour lui). Le plan ne le demande que « si le choix est exposé ».
- **Montrer la position du livreur** (étape 10) : Delivery Service la donne (décision D-04), le site ne la lit pas encore
  (GF-109). En attendant, la page dit où en est la livraison d'après le statut de la commande.
- **Recevoir les changements de statut** : Order ne les pousse pas au navigateur. La page de suivi relit la commande
  toutes les 3 secondes, jusqu'à `DELIVERED` ou `CANCELLED`.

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

Les types des réponses de Catalog et d'Order sont générés depuis [`apis/openapi/`](../../apis/openapi/README.md),
qui fait foi, dans `src/api/generated/` : ne pas les modifier à la main.

```bash
npm run contracts         # régénérer les types après un changement de contrat
npm run contracts:check   # vérifier qu'ils sont à jour (lancé par npm run lint, donc par la CI)
```

Le générateur, `openapi-typescript`, exige TypeScript 5 alors que le site utilise TypeScript 7 : `npx` le lance à
part, à une version fixée, sans l'ajouter aux dépendances.

Le formulaire d'adresse lit les pays livrés et les longueurs permises dans
[`apis/events/address.v1.schema.json`](../../apis/events/address.v1.schema.json), importé tel quel. Le site a donc
besoin du dossier `apis/` pour se construire : l'image de GF-57 partira de la racine du dépôt.

Les statuts d'une commande ne sont pas dans le contrat d'Order : ils sont recopiés dans `src/orders/orderStatus.ts`
(dette DL-57 du livret).

## Commandes

Il faut [Node.js](https://nodejs.org/) dans la version de [`.nvmrc`](.nvmrc). Depuis ce dossier :

```bash
npm ci              # installer les dépendances, une fois
npm run lint        # oxlint, puis la vérification des types générés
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
8090, et les services qu'elle appelle, Catalog et Order. Le port 5173 est imposé : c'est le seul que Keycloak
(client `goodfood-web`) et la gateway (`WEB_ORIGIN`) acceptent en local.

Avec GoodFood installé dans Minikube, la gateway et Keycloak répondent tous les deux sur `http://localhost:8080` : mettre
cette adresse dans `VITE_GATEWAY_URL`, et garder `VITE_OIDC_AUTHORITY`.

Vite écrit les variables `VITE_*` dans le code livré : elles ne doivent rien contenir de secret.
