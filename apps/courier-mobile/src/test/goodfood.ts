import { User } from 'oidc-client-ts'
import { vi } from 'vitest'
import { userManager } from '../auth/userManager'
import { GOODFOOD_URL } from '../config'

export type Reply = () => Response | Promise<Response>

const KEYCLOAK = '/realms/goodfood'
/** Là où la vraie bibliothèque de connexion demande et rend ses jetons. */
export const TOKEN = `POST ${KEYCLOAK}/protocol/openid-connect/token`
export const REVOCATION = `POST ${KEYCLOAK}/protocol/openid-connect/revoke`

const keycloakAddresses = {
  issuer: `${GOODFOOD_URL}${KEYCLOAK}`,
  authorization_endpoint: `${GOODFOOD_URL}${KEYCLOAK}/protocol/openid-connect/auth`,
  token_endpoint: `${GOODFOOD_URL}${KEYCLOAK}/protocol/openid-connect/token`,
  revocation_endpoint: `${GOODFOOD_URL}${KEYCLOAK}/protocol/openid-connect/revoke`,
}

/** Comme chez Keycloak : 5 minutes. */
export const TOKEN_LIFETIME_S = 300
const profile = { sub: 'livreur-1', name: 'Nora Lambert', iss: keycloakAddresses.issuer, aud: 'goodfood-mobile', exp: 0, iat: 0 }
const toBase64Url = (text: string) => btoa(text).replaceAll('+', '-').replaceAll('/', '_').replaceAll('=', '')

/** Une réponse qui n'arrive jamais. */
export const noAnswer: Reply = () => new Promise(() => {})
export const networkDown: Reply = () => Promise.reject(new TypeError('Failed to fetch'))
/** L'appel arrive et fait son effet, mais le réseau coupe avant que la réponse revienne. */
export const losingAnswerOf = (reply: Reply): Reply => () => {
  void reply()
  return networkDown()
}
export const problem = (status: number, code?: string): Reply => () => Response.json({ title: 'Refus', status, code }, { status })
export const json = (content: unknown): Reply => () => Response.json(content)
export const newToken = (accessToken: string): Reply =>
  json({
    access_token: accessToken,
    refresh_token: 'reprise-2',
    id_token: ['{"alg":"none"}', JSON.stringify(profile), ''].map(toBase64Url).join('.'),
    token_type: 'Bearer',
    expires_in: TOKEN_LIFETIME_S,
  })
export const refusedByKeycloak: Reply = () => Response.json({ error: 'invalid_grant' }, { status: 400 })

/**
 * Remplace la gateway et Keycloak : chaque « MÉTHODE /chemin » rend ses réponses l'une après l'autre ; la dernière se
 * répète. Un appel imprévu échoue comme un réseau coupé, et se lit dans calls().
 */
export function stubGoodFood(routes: Record<string, Reply | Reply[]>) {
  const known: Record<string, Reply | Reply[]> = {
    [`GET ${KEYCLOAK}/.well-known/openid-configuration`]: json(keycloakAddresses),
    ...routes,
  }
  const received: { route: string; token: string | null; body: unknown }[] = []
  const fetchMock = vi.fn(async (url: string | URL, init: RequestInit = {}) => {
    const route = `${init.method ?? 'GET'} ${String(url).replace(GOODFOOD_URL, '')}`
    const alreadyReceived = received.filter((call) => call.route === route).length
    received.push({ route, token: new Headers(init.headers).get('Authorization'), body: init.body })
    const replies = [known[route] ?? networkDown].flat()
    return replies[Math.min(alreadyReceived, replies.length - 1)]()
  })
  vi.stubGlobal('fetch', fetchMock)
  return {
    calls: (route: string) => received.filter((call) => call.route === route),
    routes: () => received.map((call) => call.route),
  }
}

export const courierUser = (accessToken = 'jeton-1', courierId = profile.sub) =>
  new User({
    access_token: accessToken,
    refresh_token: 'reprise-1',
    token_type: 'Bearer',
    expires_at: Math.floor(Date.now() / 1000) + TOKEN_LIFETIME_S,
    profile: { ...profile, sub: courierId },
  })

/** Un livreur connecté, comme après la page de Keycloak. */
export async function signIn(accessToken?: string, courierId?: string) {
  const user = courierUser(accessToken, courierId)
  await userManager.storeUser(user)
  await userManager.events.load(user)
}
