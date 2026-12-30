import { afterEach, describe, expect, it, vi } from 'vitest'
import { ApiError, apiRequest, errorMessage, NO_RESPONSE } from './http'

function respondWith(response: Response) {
  const fetchMock = vi.fn().mockResolvedValue(response)
  vi.stubGlobal('fetch', fetchMock)
  return fetchMock
}

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('apiRequest', () => {
  it('appelle la gateway avec le jeton de la personne', async () => {
    const fetchMock = respondWith(Response.json([{ id: 'r1' }]))

    const restaurants = await apiRequest('/catalog/restaurants', { token: 'jeton' })

    expect(restaurants).toEqual([{ id: 'r1' }])
    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe('http://gateway.test/catalog/restaurants')
    expect(init.headers.Authorization).toBe('Bearer jeton')
  })

  it("lit le titre et le détail d'une erreur problem+json", async () => {
    respondWith(Response.json({ title: 'Commande refusée', detail: 'Le total a changé.' }, { status: 422 }))

    const failure = apiRequest('/orders', { token: 'jeton', method: 'POST', body: {} })

    await expect(failure).rejects.toEqual(new ApiError(422, 'Commande refusée', 'Le total a changé.'))
  })

  it('accepte une erreur sans corps, comme le 403 du CORS de la gateway', async () => {
    respondWith(new Response(null, { status: 403 }))

    await expect(apiRequest('/orders/1', { token: 'jeton' })).rejects.toMatchObject({ status: 403 })
  })

  it("signale qu'aucune réponse n'est arrivée quand le réseau est coupé", async () => {
    vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new TypeError('Failed to fetch')))

    await expect(apiRequest('/orders/1', { token: 'jeton' })).rejects.toMatchObject({ status: NO_RESPONSE })
  })
})

describe('errorMessage', () => {
  it('donne le détail du service quand il en a un', () => {
    expect(errorMessage(new ApiError(422, 'Commande refusée', 'Adresse de livraison absente.'))).toBe(
      'Adresse de livraison absente.',
    )
  })

  it("invite à se reconnecter quand la session a expiré, sans détail technique", () => {
    expect(errorMessage(new ApiError(401, 'Jeton refusé'))).toBe('Votre session a expiré. Reconnectez-vous pour continuer.')
  })

  it("ne montre pas le message d'une erreur qui ne vient pas de l'API", () => {
    expect(errorMessage(new Error('Cannot read properties of undefined'))).toBe('Une erreur inattendue est survenue. Réessayez.')
  })
})
