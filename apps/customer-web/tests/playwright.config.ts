import { defineConfig, devices } from '@playwright/test'

// Lancé par tests/end-to-end/run-site.sh, qui donne l'adresse de GoodFood et les comptes de démonstration.
export default defineConfig({
  testDir: '.',
  outputDir: '../test-results/journey',
  // Une commande attend quatre services, l'un après l'autre.
  timeout: 120_000,
  // La Saga renvoie après 30 s un message resté sans réponse : la commande avance encore.
  expect: { timeout: 60_000 },
  // Une seule cliente et un seul livreur de démonstration : les parcours passent l'un après l'autre.
  workers: 1,
  forbidOnly: true,
  reporter: 'list',
  use: {
    baseURL: process.env.PUBLIC_URL,
    locale: 'fr-FR',
    // Une capture suffit pour comprendre un échec. Pas de trace : elle garde les jetons, et la CD est publique.
    screenshot: 'only-on-failure',
    trace: 'off',
    video: 'off',
  },
  projects: [
    { name: 'chrome', use: { ...devices['Desktop Chrome'] } },
    // Le moteur de Safari rejoue la connexion et la commande livrée, là où les navigateurs diffèrent.
    { name: 'safari', use: { ...devices['Desktop Safari'] }, grep: /@safari/ },
  ],
})
