# Stack du site client React

## Question

24/12/2026, GF-56. Avec quelles versions monter le site client (Vite, React, TypeScript), comment y garder le jeton
Keycloak, et comment tirer les types de l'API des contrats OpenAPI ?

## Réponse

- **Modèle officiel de Vite** (`npm create vite@latest -- --template react-ts`, `create-vite` 9.4.2) : Vite 8.4,
  React 19.3, TypeScript 7.1. Il ne propose plus ESLint, mais **oxlint** (`.oxlintrc.json`, règles `react` et
  `typescript`).
- **Versions de Node** : Vitest 5.1 (`^22.12 || ^24 || >=26`), jsdom 31 (`^22.22.2 || ^24.15 || >=26`) et React Router
  8.5 (`>=22.22`) refusent Node 20. Vite 8 et oxlint acceptent encore `^20.19`. Lu dans le champ `engines` des paquets
  installés.
- **React Router 8** : le paquet `react-router-dom` n'existe plus. Tout s'importe de `react-router` (`BrowserRouter`,
  `Routes`, `Route`, `Navigate`, `useNavigate`), et ce qui touche au DOM, de `react-router/dom`.
- **oidc-client-ts 3.5** : PKCE est obligatoire avec le flux `code`, le seul accepté. Le jeton va par défaut dans
  `sessionStorage` (`userStore`). `new WebStorageStateStore({ store: new InMemoryWebStorage() })` le garde en mémoire.
  L'état de la redirection (`stateStore`) reste dans `localStorage` : il doit survivre au passage par Keycloak.
- **openapi-typescript 7.13** : génère des types depuis un contrat OpenAPI 3.1, avec `--check` pour vérifier qu'ils
  sont à jour (essayé : code 1 sur un type modifié, 0 après la remise en état). Mais il demande TypeScript `^5`, en
  conflit avec le TypeScript 7 du modèle (`npm install` refuse, `ERESOLVE`). `npx -p openapi-typescript@7.13.0 -p
  typescript@5.9.3` le lance à part.
- **Fin de ligne** : sous Windows avec `core.autocrlf=true`, Git passerait les types générés en CRLF au checkout.
  `--check` compare octet par octet et échouerait. Une ligne `eol=lf` dans `.gitattributes` l'évite.
- **Vitest sous Windows** : lancé depuis Git Bash après `cd /c/...`, le dossier courant commence par `C:` et non `c:`.
  Chaque fichier de tests échoue alors avec « Vitest failed to find the current suite » (cause supposée, non
  vérifiée : Vitest chargé deux fois, sous deux chemins). Depuis PowerShell, ou depuis un terminal ouvert dans le dossier, tout passe. Essayé le 24/12/2026
  avec Vitest 5.1.2 ; la CI, sous Linux, n'est pas touchée.
- **React 19 et ses types** : `FormEvent` est déprécié ; pour un envoi de formulaire, `SubmitEvent<HTMLFormElement>`.

## Sources

- Documentation de React Router 8.4 (`docs/upgrading/v7.md`, `docs/start/declarative/routing.md`), d'oidc-client-ts
  3.5.0 (`docs/index.md`, `docs/migration.md`, API `WebStorageStateStore` et `InMemoryWebStorage`), de Vitest et de
  openapi-typescript (`openapi-ts.dev/cli`), lues par Context7.
- `npm view <paquet> version` le 24/12/2026, et le champ `engines` des paquets installés.
- Essai : le parcours du site sur un poste, avec Keycloak 26.8.4 et le realm `goodfood`, la gateway, Catalog et Order
  (connexion, menu, panier, commande, suivi). Le passage du statut à `DELIVERED` a été simulé dans la base d'Order,
  faute de Payment et de Saga dans cet essai.

## Limites

- Les versions bougent vite : relire `engines` avant de changer la version de Node de la CI.
- Le renouvellement du jeton (`automaticSilentRenew`) n'a pas été vu en action : l'essai a duré moins de 5 minutes.

## Pourra resservir pour

GF-57 (tests du parcours, image, Helm), l'appli mobile (GF-59, GF-60), et tout module Node de la CI.
