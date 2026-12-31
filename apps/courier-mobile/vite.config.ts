import react from '@vitejs/plugin-react'
import { defineConfig } from 'vitest/config'

export default defineConfig({
  plugins: [react()],
  test: {
    include: ['src/**/*.test.{ts,tsx}'],
    environment: 'jsdom',
    setupFiles: ['./src/test/setup.ts'],
    // Le résultat de chaque test, que la CI affiche dans le résumé du run et joint à celui-ci.
    reporters: ['default', ['junit', { outputFile: 'test-results/vitest.xml' }]],
    // npm test mesure la couverture ; la CI envoie coverage/lcov.info à Sonar (sonar-project.properties).
    coverage: {
      provider: 'v8',
      include: ['src/**/*.{ts,tsx}'],
      exclude: ['src/**/*.test.{ts,tsx}', 'src/test/**'],
      // Chemins écrits depuis la racine du dépôt : Sonar analyse tout le dépôt, et retrouve ainsi chaque fichier.
      // « lcovonly » et non « lcov », qui écrit aussi des pages HTML que Sonar lirait comme du code.
      reporter: ['text-summary', ['lcovonly', { projectRoot: '../..' }]],
    },
  },
})
