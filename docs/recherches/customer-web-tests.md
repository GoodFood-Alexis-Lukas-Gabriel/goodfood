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
  navigateurs. Un parcours dans un vrai navigateur, après le déploiement, reste nécessaire (risque APP-7 de la
  [stratégie de tests](../test-strategy.md)).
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
