# customer-web

Commandes et règles : @README.md

- Le jeton reste en mémoire (`userStore` en `InMemoryWebStorage`, dans `src/auth/userManager.ts`). Ne jamais le ranger dans `localStorage`, `sessionStorage` ni un cookie lisible par le script, et ne jamais l'écrire dans la console.
- Les types de l'API viennent de `apis/openapi/` par `npm run contracts` : ne pas modifier `src/api/generated/` à la main, ne pas y recopier un type.
- Un contexte React et ses hooks vont dans un fichier `.ts` à part (`authContext.ts`, `cartContext.ts`), le composant Provider dans un `.tsx` : `oxlint` refuse un fichier qui exporte les deux (rafraîchissement à chaud).
- `oxlint` tourne avec `--deny-warnings` : un avertissement fait échouer la CI.
