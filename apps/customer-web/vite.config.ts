import react from '@vitejs/plugin-react'
import { defineConfig } from 'vitest/config'

export default defineConfig({
  plugins: [react()],
  server: {
    // Le seul site que la gateway (WEB_ORIGIN) et Keycloak (client goodfood-web) acceptent en local.
    port: 5173,
    strictPort: true,
  },
  test: {
    environment: 'jsdom',
    setupFiles: ['./src/test/setup.ts'],
    // Les tests n'appellent ni la gateway ni Keycloak : ces adresses ne servent qu'à lire la configuration.
    env: {
      VITE_GATEWAY_URL: 'http://gateway.test',
      VITE_OIDC_AUTHORITY: 'http://keycloak.test/realms/goodfood',
      VITE_OIDC_CLIENT_ID: 'goodfood-web',
    },
  },
})
