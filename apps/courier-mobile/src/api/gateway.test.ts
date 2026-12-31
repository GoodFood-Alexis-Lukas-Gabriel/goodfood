import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import { SessionEndedError } from '../auth/session'
import { userManager } from '../auth/userManager'
import { json, networkDown, newToken, noAnswer, problem, refusedByKeycloak, signIn, stubGoodFood, TOKEN } from '../test/goodfood'
import { get, post } from './gateway'
import { NoResponseError, RESPONSE_TIME_LIMIT_MS } from './timeLimit'

const LIST = 'GET /delivery/deliveries/available'
const list = () => get('/delivery/deliveries/available')
const tokenRefused = problem(401)
const isSignedIn = async () => (await userManager.getUser()) !== null

beforeEach(() => signIn('jeton-1'))
afterEach(async () => {
  vi.useRealTimers()
  await userManager.removeUser()
  vi.unstubAllGlobals()
})

test('appelle la gateway avec le jeton du livreur', async () => {
  const goodfood = stubGoodFood({ [LIST]: json(['course']) })
  await expect(list()).resolves.toEqual(['course'])
  expect(goodfood.calls(LIST)).toMatchObject([{ token: 'Bearer jeton-1' }])
})

test('envoie un corps en JSON, et accepte une réponse vide', async () => {
  const goodfood = stubGoodFood({ 'POST /x': () => new Response(null, { status: 204 }) })
  await expect(post('/x', { latitude: 50 })).resolves.toBeUndefined()
  expect(goodfood.calls('POST /x')).toMatchObject([{ body: '{"latitude":50}' }])
})

test('rend le code du refus, pour que l’écran sache quoi dire', async () => {
  stubGoodFood({ [LIST]: problem(409, 'ALREADY_ACCEPTED') })
  await expect(list()).rejects.toMatchObject({ status: 409, code: 'ALREADY_ACCEPTED' })
})

test('comprend une erreur sans corps, comme certaines de la gateway', async () => {
  stubGoodFood({ [LIST]: () => new Response('', { status: 503 }) })
  await expect(list()).rejects.toMatchObject({ status: 503, code: undefined })
})

test('un jeton refusé est renouvelé, et l’appel rejoué avec le nouveau', async () => {
  const goodfood = stubGoodFood({ [LIST]: [tokenRefused, json([])], [TOKEN]: newToken('jeton-2') })
  await expect(list()).resolves.toEqual([])
  expect(goodfood.calls(LIST)).toMatchObject([{ token: 'Bearer jeton-1' }, { token: 'Bearer jeton-2' }])
})

test('un jeton neuf refusé aussi : l’appel n’est rejoué qu’une fois, et le livreur reste connecté', async () => {
  const goodfood = stubGoodFood({ [LIST]: tokenRefused, [TOKEN]: newToken('jeton-2') })
  await expect(list()).rejects.toMatchObject({ status: 401 })
  expect(goodfood.calls(LIST)).toHaveLength(2)
  expect(await isSignedIn()).toBe(true)
})

test('deux appels refusés en même temps partagent un seul renouvellement', async () => {
  const goodfood = stubGoodFood({ [LIST]: [tokenRefused, tokenRefused, json([])], [TOKEN]: newToken('jeton-2') })
  await Promise.all([list(), list()])
  expect(goodfood.calls(TOKEN)).toHaveLength(1)
})

test('un appel refusé après le renouvellement d’un autre prend le nouveau jeton', async () => {
  let refuseLateCall = () => {}
  const lateRefusal = () => new Promise<Response>((resolve) => (refuseLateCall = () => resolve(new Response('', { status: 401 }))))
  const goodfood = stubGoodFood({ [LIST]: [lateRefusal, tokenRefused, json([])], [TOKEN]: newToken('jeton-2') })
  const lateCall = list()
  await list()
  refuseLateCall()
  await lateCall
  expect(goodfood.calls(TOKEN)).toHaveLength(1)
})

test('Keycloak refuse le renouvellement : la connexion est terminée', async () => {
  stubGoodFood({ [LIST]: tokenRefused, [TOKEN]: refusedByKeycloak })
  await expect(list()).rejects.toBeInstanceOf(SessionEndedError)
  expect(await isSignedIn()).toBe(false)
})

test.each([
  ['le réseau est coupé', networkDown],
  ['Keycloak est en panne', () => new Response('', { status: 503 })],
  ['Keycloak répond une erreur passagère', () => Response.json({ error: 'temporarily_unavailable' }, { status: 503 })],
])('pendant le renouvellement, %s : l’appel échoue, le livreur reste connecté', async (_, tokenReply) => {
  stubGoodFood({ [LIST]: tokenRefused, [TOKEN]: tokenReply })
  await expect(list()).rejects.not.toBeInstanceOf(SessionEndedError)
  expect(await isSignedIn()).toBe(true)
})

test('sans connexion, aucun appel ne part', async () => {
  await userManager.removeUser()
  const goodfood = stubGoodFood({})
  await expect(list()).rejects.toBeInstanceOf(SessionEndedError)
  expect(goodfood.routes()).toEqual([])
})

test.each([
  ['la gateway', { [LIST]: noAnswer }],
  ['Keycloak', { [LIST]: tokenRefused, [TOKEN]: noAnswer }],
])('%s ne répond jamais : l’appel rend la main au bout du délai', async (_, routes) => {
  vi.useFakeTimers()
  stubGoodFood(routes)
  const givenUp = expect(list()).rejects.toBeInstanceOf(NoResponseError)
  await vi.advanceTimersByTimeAsync(RESPONSE_TIME_LIMIT_MS)
  await givenUp
})

test('réseau coupé : pas de réponse', async () => {
  stubGoodFood({ [LIST]: networkDown })
  await expect(list()).rejects.toBeInstanceOf(NoResponseError)
})
