import react from '@vitejs/plugin-react'
import { defineConfig } from 'vitest/config'

export default defineConfig({
  plugins: [react()],
  server: {
    // Hors de l'adresse de la gateway, la seule que celle-ci (WEB_ORIGIN) et Keycloak (client goodfood-web) acceptent.
    port: 5173,
    strictPort: true,
  },
  test: {
    // tests/ est le parcours dans un vrai navigateur : npm run test:journey le lance, pas Vitest.
    include: ['src/**/*.test.{ts,tsx}', 'scripts/*.test.ts'],
    environment: 'jsdom',
    setupFiles: ['./src/test/setup.ts'],
    // Les tests n'appellent ni la gateway ni Keycloak : ces adresses ne servent qu'à lire la configuration.
    env: {
      VITE_GATEWAY_URL: 'http://gateway.test',
      VITE_OIDC_AUTHORITY: 'http://keycloak.test/realms/goodfood',
      VITE_OIDC_CLIENT_ID: 'goodfood-web',
    },
    // Le résultat de chaque test, que la CI affiche dans le résumé du run et joint à celui-ci.
    reporters: ['default', ['junit', { outputFile: 'test-results/vitest.xml' }]],
    // npm test mesure la couverture ; la CI envoie coverage/lcov.info à Sonar (sonar-project.properties).
    coverage: {
      provider: 'v8',
      include: ['src/**/*.{ts,tsx}', 'scripts/*.mjs'],
      // Les types générés depuis apis/openapi/ et le code des tests ne sont pas à couvrir.
      exclude: ['src/api/generated/**', 'src/**/*.test.{ts,tsx}', 'src/test/**', 'src/vite-env.d.ts'],
      // Chemins écrits depuis la racine du dépôt : Sonar analyse tout le dépôt, et retrouve ainsi chaque fichier.
      // « lcovonly » et non « lcov », qui écrit aussi des pages HTML que Sonar lirait comme du code.
      reporter: ['text-summary', ['lcovonly', { projectRoot: '../..' }]],
    },
  },
})
