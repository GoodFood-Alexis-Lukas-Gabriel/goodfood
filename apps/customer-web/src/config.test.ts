import { afterEach, describe, expect, it, vi } from 'vitest'

/** config.ts lit ses variables une seule fois, quand il est chargé : chaque cas le recharge avec les siennes. */
async function loadConfigWith(variables: Record<string, string | undefined>) {
  for (const [name, value] of Object.entries(variables)) {
    vi.stubEnv(name, value)
  }
  vi.resetModules()
  const { config } = await import('./config')
  return config
}

afterEach(() => {
  vi.unstubAllEnvs()
})

describe('config', () => {
  it("se déduit de l'adresse de la page quand aucune variable n'est donnée, comme dans l'image", async () => {
    const config = await loadConfigWith({
      VITE_GATEWAY_URL: undefined,
      VITE_OIDC_AUTHORITY: undefined,
      VITE_OIDC_CLIENT_ID: undefined,
    })

    expect(config).toEqual({
      gatewayUrl: window.location.origin,
      oidcAuthority: `${window.location.origin}/realms/goodfood`,
      oidcClientId: 'goodfood-web',
    })
  })

  it('prend les adresses données, pour un site qui a la sienne', async () => {
    const config = await loadConfigWith({
      VITE_GATEWAY_URL: 'http://localhost:8090',
      VITE_OIDC_AUTHORITY: 'http://localhost:8080/realms/goodfood',
      VITE_OIDC_CLIENT_ID: 'autre-client',
    })

    expect(config).toEqual({
      gatewayUrl: 'http://localhost:8090',
      oidcAuthority: 'http://localhost:8080/realms/goodfood',
      oidcClientId: 'autre-client',
    })
  })
})
