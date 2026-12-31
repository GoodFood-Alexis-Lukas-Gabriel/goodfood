# courier-mobile

Commandes et règles : @README.md

- Le jeton reste en mémoire (`userStore` en `InMemoryWebStorage`, dans `src/auth/userManager.ts`). Ne jamais le ranger dans le téléphone, et ne jamais l'écrire dans la console ni dans une adresse : Android recopie les adresses ouvertes dans son journal.
- Tout appel a une limite de temps : ceux de la gateway passent par `src/api/gateway.ts`, ceux de Keycloak par `withTimeLimit`. Capacitor n'en met aucune à un `POST`, et ignore l'ordre d'arrêt d'un `fetch`.
- Les extensions de Capacitor se remplacent une par une dans les tests, avec les fonctions voulues (`vi.mock('@capacitor/browser', () => ({ Browser: { open: vi.fn() } }))`) : Vitest ne sait pas les imiter tout seul.
- Dans `android/`, ne pas modifier `capacitor.settings.gradle` ni `app/capacitor.build.gradle` : Capacitor les réécrit.
- `android/gradle.lockfile` fige les bibliothèques Android, et Trivy y cherche leurs failles. Après une montée de Capacitor, le refaire depuis `android/` : `./gradlew :app:dependencies --write-locks`. Sinon, l'appli ne se construit plus.
- Un contexte React et ses hooks vont dans un fichier `.ts` à part, le composant Provider dans un `.tsx` : `oxlint` refuse un fichier qui exporte les deux.
- `oxlint` tourne avec `--deny-warnings` : un avertissement fait échouer la CI.
