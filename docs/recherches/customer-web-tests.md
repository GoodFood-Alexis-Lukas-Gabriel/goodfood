# Tester le parcours et l'accessibilité du site client

## Question

30/12/2026, GF-57. Le ticket demande un test du parcours de commande et un contrôle d'accessibilité de base, verts dans
la CI. Peut-on les jouer à chaque PR, sans navigateur ni cluster, et qu'est-ce que ce moyen ne voit pas ?

## Réponse

**Oui, dans `npm test`** : le site entier est rendu dans jsdom (un navigateur simulé en JavaScript, déjà utilisé par nos
tests), avec une gateway imitée, et `axe-core` contrôle chaque page traversée. Le test va des restaurants à « Livrée »,
puis à « Mes commandes », en une demi-seconde (`apps/customer-web/src/App.test.tsx`).

Des fautes ajoutées exprès, une par une, pour savoir qui les voit :

| Faute | Vue par |
|---|---|
| Libellé détaché d'un champ (« Pays », « Instructions ») | axe, dans jsdom |
| Bouton sans nom | axe, dans jsdom |
| Route `/panier` cassée | le parcours, dans jsdom |
| Texte trop clair | axe, dans un vrai navigateur seulement |
| Logo qui montre « GOOD FOOD » et s'annonçait « GoodFood » | axe, dans un vrai navigateur ; dans jsdom, il est seulement « à vérifier » |
| `<div>` cliquable à la place d'un bouton | pas axe : un test qui cherche un bouton par son nom |

- **Ce qu'il faut couper dans jsdom** : la règle `color-contrast`. jsdom ne dessine rien, et la documentation d'axe
  demande de la désactiver.
- **Ce que ce moyen ne prouve pas** : la vraie gateway, le vrai Keycloak, le contraste et les différences entre
  navigateurs. Un parcours dans un vrai navigateur, après le déploiement, les contrôle (risque APP-7 de la
  [stratégie de tests](../test-strategy.md), section suivante).
- **Dans un vrai Chromium** (site construit, gateway et Keycloak imités, 9 pages ou états, en 1280 et 390 pixels de
  large), axe n'a trouvé qu'une faute, celle du logo. Elle est corrigée. De la connexion à la commande, tout se fait au
  clavier seul ; le suivi et « Mes commandes » n'ont pas été essayés ainsi.

Paquets comparés le 30/12/2026 :

| Paquet | Constat | |
|---|---|---|
| `axe-core` 4.14.1, appelé directement | Une dizaine de lignes dans le test | retenu |
| `vitest-axe` 0.1.0 | Pas de nouvelle version depuis janvier 2025 | écarté |
| `jest-axe` 11.0.0 | Fige `axe-core` 4.12.1 : une deuxième version d'axe à côté de la nôtre | écarté |

**Piège** : dans un test, ne pas écrire un vrai UUID comme clé de commande. Gitleaks 8.30.1 prend `orderKey: '<UUID>'`
pour une clé d'API, et le contrôle `secrets` refuse la PR. `'cle-du-panier'` passe.

## Le parcours dans un vrai navigateur

**Playwright, après chaque déploiement** (`apps/customer-web/tests/`), contre le vrai GoodFood. Essayé le 30/12/2026 dans un
cluster d'essai, avec l'image `mcr.microsoft.com/playwright:v1.66.0-noble` : quatre parcours verts en 32 secondes.

- **Le moteur de Safari se connecte et commande en HTTP sur `localhost`.** On pouvait en douter : il n'enregistre pas un
  cookie `Secure` reçu en HTTP, même sur `localhost` ([WebKit 232088](https://bugs.webkit.org/show_bug.cgi?id=232088)).
  Keycloak reconnaît Safari et lui envoie des cookies sans `Secure`
  ([`SecureContextResolver`](https://github.com/keycloak/keycloak/blob/26.8.4/services/src/main/java/org/keycloak/utils/SecureContextResolver.java)).
  C'est le moteur WebKit de Playwright sous Linux, pas un Safari sur un Mac.
- **Le journal de la CD est public.** Cinq appels de Playwright y écrivent un secret quand ils échouent :

  | Appel | Ce qu'il écrit | À la place |
  |---|---|---|
  | `fill()` | le mot de passe | `locator.evaluate` |
  | le client `request` | le jeton | le `fetch` de Node |
  | `route.fetch()`, qui se sert du même client | le jeton du navigateur | ne pas s'en servir |
  | `waitForURL()` pendant la connexion | le code de connexion | `expect.poll` sur `page.url()` |
  | tout `expect` ou clic qui attend un élément pendant que la page change d'adresse | chaque adresse traversée, donc le code de connexion au retour de Keycloak | le même `expect.poll`, avant tout autre appel |

  Sept échecs provoqués exprès dans le cluster, sur la commande livrée et avec le moteur de Chrome (mauvais mot de passe,
  jetons refusés, page et statut introuvables, GoodFood fermé, appel à une autre adresse) : tous vus, et aucun mot de
  passe, jeton ni code de connexion dans leurs journaux. Une relecture a ensuite trouvé la dernière ligne du tableau, avec
  une gateway et un Keycloak imités : une connexion refusée à son retour écrivait son code. Rejouée après la correction,
  à la première connexion et après un rechargement : plus rien.
- **Attendre la fin du chargement avant axe.** Le titre s'affiche avant les données : sans cette attente, axe contrôlait une
  page encore vide et ne voyait pas une faute dans la liste.
- **Écouter `pageerror` en plus de `console`.** Une erreur JavaScript que rien n'attrape n'arrive pas par `console`.
- **`@axe-core/playwright` amène sa propre version de `playwright-core`** si elle n'est pas la même que celle de
  `@playwright/test` : `tsc` refuse alors de mélanger les deux types `Page`. `npm dedupe` n'en garde qu'une.

## Sources

- README d'`axe-core` 4.14.1 : « Currently the `color-contrast` rule is known not to work with JSDOM ».
- `npm view` le 30/12/2026, pour les versions, les dates et les dépendances des paquets.
- Essais sur un poste, dans une copie du site : jsdom 31.3, Vitest 5.1.2, Chromium 156.

## Limites

- axe ne trouve que ce qu'une machine peut voir. Un ordre de lecture confus lui échappe, et aucun essai n'a été fait avec
  un vrai lecteur d'écran.
- Vu à l'œil, pas corrigé : le titre de l'onglet reste « GoodFood » sur toutes les pages, et le focus repart au début de
  la page à chaque changement de page. La bordure des champs est très claire : d'après le CSS, elle est sous le contraste
  de 3 pour 1 demandé aux contours, ce qu'axe ne contrôle pas.
- La page de connexion est celle de Keycloak : son accessibilité n'a pas été contrôlée.

## Pourra resservir pour

GF-57 (parcours dans un vrai navigateur), GF-109 (position du livreur sur la page de suivi), GF-59 et GF-60 (appli du
livreur).
