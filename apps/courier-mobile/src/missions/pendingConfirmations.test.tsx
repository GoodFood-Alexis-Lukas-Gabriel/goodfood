import { act, cleanup, fireEvent, screen } from '@testing-library/react'
import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import { listMine } from '../api/missions'
import { RESPONSE_TIME_LIMIT_MS } from '../api/timeLimit'
import { userManager } from '../auth/userManager'
import { expectAccessible, launchApp, openApp } from '../test/courierApp'
import { actionOn, AVAILABLE, fakeDelivery, MINE, mission } from '../test/delivery'
import {
  json,
  losingAnswerOf,
  networkDown,
  newToken,
  noAnswer,
  problem,
  refusedByKeycloak,
  REVOCATION,
  signIn,
  TOKEN,
  type Reply,
} from '../test/goodfood'
import { pendingConfirmationsOf } from './pendingConfirmations'

vi.mock('@capacitor/browser', () => ({ Browser: { open: vi.fn() } }))
vi.mock('@capacitor/app', () => ({
  App: { addListener: async () => ({ remove: async () => {} }), getLaunchUrl: async () => undefined },
}))
vi.mock('@capacitor/geolocation', () => ({
  Geolocation: {
    checkPermissions: async () => ({ location: 'granted', coarseLocation: 'granted' }),
    watchPosition: async () => 'ecoute',
    clearWatch: async () => {},
  },
}))

const RETRY_MS = 5_000
const PICKUP = actionOn('c1', 'pickup')
const COMPLETE = actionOn('c1', 'complete')
const OF_COURSE_1 = { at: '/courses/c1' }
const OUTAGE_NOTICE = 'GoodFood ne répond pas. La livraison est notée, elle partira toute seule.'

let isNetworkCut = false
/** Les mêmes réponses, derrière un réseau que le test coupe et rétablit. */
const overNetwork = (routes: Record<string, Reply>): Record<string, Reply> =>
  Object.fromEntries(Object.entries(routes).map(([route, reply]) => [route, () => (isNetworkCut ? networkDown() : reply())]))

const wait = (milliseconds: number) => act(() => vi.advanceTimersByTimeAsync(milliseconds))
const press = async (name: string) => {
  await wait(1_000)
  await act(async () => fireEvent.click(screen.getByRole('button', { name })))
}
const follow = async (name: string | RegExp) => {
  await wait(1_000)
  await act(async () => fireEvent.click(screen.getByRole('link', { name })))
}
const expectTitle = (name: string) => expect(screen.getByRole('heading', { level: 1, name })).toBeInTheDocument()
const stepsDone = () => screen.getAllByRole('listitem').filter((step) => step.textContent?.endsWith('fait')).length
const signOutButton = () => screen.getByText('Se déconnecter').closest('button')
const onlyActions = (routes: string[]) => routes.filter((route) => route === PICKUP || route === COMPLETE)

beforeEach(() => {
  vi.useFakeTimers()
  localStorage.clear()
  isNetworkCut = false
})
afterEach(async () => {
  vi.useRealTimers()
  await act(() => userManager.removeUser())
  vi.unstubAllGlobals()
})

test.each([
  ['réseau coupé', networkDown, 'Pas de réseau. La livraison est notée, elle partira toute seule au retour.'],
  ['Delivery en panne', problem(503, 'DATABASE_UNAVAILABLE'), OUTAGE_NOTICE],
  ['jeton neuf refusé aussi', problem(401), OUTAGE_NOTICE],
])('%s pendant la remise : elle est notée, l’écran ne recule pas, et elle part toute seule', async (_, failure, notice) => {
  const delivery = fakeDelivery([mission('c1', 'IN_TRANSIT')])
  let isDown = true
  const complete = () => (isDown ? failure() : delivery[COMPLETE]())
  const goodfood = await openApp({ ...delivery, [COMPLETE]: complete, [TOKEN]: newToken('jeton-2') }, OF_COURSE_1)
  await press('Commande livrée')

  // La liste, elle, se relit : Delivery y donne encore la course « en route ».
  for (const elapsed of [0, RETRY_MS, 3 * RETRY_MS]) {
    await wait(elapsed)
    expect(screen.getByText(notice)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Livraison en attente d’envoi' })).toBeDisabled()
    expect(stepsDone()).toBe(3)
  }

  isDown = false
  await wait(RETRY_MS)
  expectTitle('Course terminée')
  const sentSoFar = goodfood.calls(COMPLETE).length
  await wait(3 * RETRY_MS)
  expect(goodfood.calls(COMPLETE)).toHaveLength(sentSoFar)
  expect(pendingConfirmationsOf('livreur-1')).toEqual([])
})

test('réponse normale : l’appli dit « Envoi… », sans parler de réseau', async () => {
  const delivery = fakeDelivery([mission('c1', 'IN_TRANSIT')])
  const slowly: Reply = () => new Promise((resolve) => setTimeout(() => resolve(delivery[COMPLETE]()), 2_000))
  await openApp({ ...delivery, [COMPLETE]: slowly }, OF_COURSE_1)
  await press('Commande livrée')
  expect(screen.getByRole('button', { name: 'Envoi…' })).toBeDisabled()
  expect(screen.queryByText(/est notée/)).not.toBeInTheDocument()
  await wait(2_000)
  expectTitle('Course terminée')
})

test('récupérée puis livrée sans réseau : la remise attend que la récupération ait sa réponse', async () => {
  const goodfood = await openApp(overNetwork(fakeDelivery([mission('c1', 'ACCEPTED')])), OF_COURSE_1)
  isNetworkCut = true
  await press('Commande récupérée')
  expectTitle('Livrez la commande')
  expect(screen.getByText('Pas de réseau. La récupération est notée, elle partira toute seule au retour.')).toBeInTheDocument()
  await press('Commande livrée')
  expect(screen.getByRole('button', { name: 'Livraison en attente d’envoi' })).toBeDisabled()
  expect(screen.getByText(/La livraison est notée/)).toBeInTheDocument()
  await wait(2 * RETRY_MS)
  expect(goodfood.calls(COMPLETE)).toHaveLength(0)

  isNetworkCut = false
  await wait(RETRY_MS)
  expectTitle('Course terminée')
  expect(onlyActions(goodfood.routes()).slice(-2)).toEqual([PICKUP, COMPLETE])
  expect(goodfood.calls(COMPLETE)).toHaveLength(1)
})

test('GoodFood reste muet, puis répond trop tard : la remise renvoyée suffit, et l’écran de fin reste', async () => {
  let answerLate = () => {}
  const late: Reply = () => new Promise((resolve) => (answerLate = () => resolve(Response.json(mission('c1', 'IN_TRANSIT')))))
  const delivery = fakeDelivery([mission('c1', 'IN_TRANSIT')])
  const goodfood = await openApp({ ...delivery, [COMPLETE]: [late, delivery[COMPLETE]] }, OF_COURSE_1)
  await press('Commande livrée')
  await wait(RESPONSE_TIME_LIMIT_MS)
  expect(screen.getByRole('button', { name: 'Livraison en attente d’envoi' })).toBeDisabled()
  await wait(RETRY_MS)
  expectTitle('Course terminée')
  await act(async () => answerLate())
  await wait(2 * RETRY_MS)
  expectTitle('Course terminée')
  expect(goodfood.calls(COMPLETE)).toHaveLength(2)
})

test('la remise arrive mais sa réponse se perd : la course quitte la liste de Delivery, pas l’écran du livreur', async () => {
  const delivery = fakeDelivery([mission('c1', 'IN_TRANSIT')])
  await openApp({ ...delivery, [COMPLETE]: [losingAnswerOf(delivery[COMPLETE]), networkDown, delivery[COMPLETE]] }, OF_COURSE_1)
  await press('Commande livrée')
  await wait(RETRY_MS)
  expect(await listMine()).toEqual([])
  expectTitle('Livrez la commande')
  expect(screen.getByRole('button', { name: 'Livraison en attente d’envoi' })).toBeDisabled()
  await wait(RETRY_MS)
  expectTitle('Course terminée')
})

test('la récupération arrive mais sa réponse se perd : le livreur continue, et le message s’en va au prochain envoi', async () => {
  const delivery = fakeDelivery([mission('c1', 'ACCEPTED')])
  const goodfood = await openApp(
    { ...delivery, [PICKUP]: [losingAnswerOf(delivery[PICKUP]), delivery[PICKUP]], [COMPLETE]: noAnswer },
    OF_COURSE_1,
  )
  await press('Commande récupérée')
  expect(screen.getByText(/La récupération est notée/)).toBeInTheDocument()
  await wait(RETRY_MS)
  expect(screen.queryByText(/La récupération est notée/)).not.toBeInTheDocument()
  expectTitle('Livrez la commande')
  expect(goodfood.calls(PICKUP)).toHaveLength(2)
  // La coupure est finie : l'étape suivante part normalement.
  await press('Commande livrée')
  expect(screen.getByRole('button', { name: 'Envoi…' })).toBeDisabled()
})

test('la récupération est enregistrée, puis la liste ne se relit plus : l’écran ne revient pas au restaurant', async () => {
  const delivery = fakeDelivery([mission('c1', 'ACCEPTED')])
  const { [MINE]: mine, [AVAILABLE]: available, ...actions } = delivery
  await openApp({ ...actions, ...overNetwork({ [MINE]: mine, [AVAILABLE]: available }) }, OF_COURSE_1)
  isNetworkCut = true
  await press('Commande récupérée')
  await wait(RETRY_MS)
  expect(pendingConfirmationsOf('livreur-1')).toEqual([])
  expectTitle('Livrez la commande')
})

test('la liste se relit pendant l’attente : la course y reste une seule fois, et une autre peut en disparaître', async () => {
  const isUnderWay = mission('c1', 'IN_TRANSIT')
  const cancelled = mission('c2', 'ACCEPTED', '41 rue Colbert')
  const mine = [json([isUnderWay, cancelled]), json([isUnderWay])]
  await openApp({ ...fakeDelivery([isUnderWay]), [MINE]: mine, [COMPLETE]: networkDown }, OF_COURSE_1)
  await press('Commande livrée')
  await follow('Retour aux courses')
  expect(screen.getByText('41 rue Colbert, Lille')).toBeInTheDocument()
  await wait(RETRY_MS)
  expect(screen.getAllByText('En attente d’envoi')).toHaveLength(1)
  expect(screen.queryByText('41 rue Colbert, Lille')).not.toBeInTheDocument()
})

test('deux remises gardées, la première enregistrée : l’autre reste dans le téléphone', async () => {
  const missions = [mission('c1', 'IN_TRANSIT'), mission('c2', 'IN_TRANSIT', '41 rue Colbert')]
  await openApp(overNetwork({ ...fakeDelivery(missions), [actionOn('c2', 'complete')]: networkDown }), OF_COURSE_1)
  isNetworkCut = true
  await press('Commande livrée')
  await follow('Retour aux courses')
  await follow(/41 rue Colbert/)
  await press('Commande livrée')
  isNetworkCut = false
  await wait(RETRY_MS)
  expect(pendingConfirmationsOf('livreur-1')).toMatchObject([{ missionId: 'c2' }])
})

test('appli arrêtée sans réseau, puis relancée : la remise part à la connexion, sans nouvel appui', async () => {
  const goodfood = await openApp(overNetwork(fakeDelivery([mission('c1', 'IN_TRANSIT')])), OF_COURSE_1)
  isNetworkCut = true
  await press('Commande livrée')
  cleanup()
  const sentBefore = goodfood.calls(COMPLETE).length

  isNetworkCut = false
  launchApp()
  await wait(2 * RETRY_MS)
  expect(goodfood.calls(COMPLETE)).toHaveLength(sentBefore)
  await act(() => signIn())
  expect(goodfood.calls(COMPLETE)).toHaveLength(sentBefore + 1)
  expect(screen.getByText(/Aucune course pour l’instant/)).toBeInTheDocument()
  expect(screen.queryByRole('heading', { name: 'En cours' })).not.toBeInTheDocument()
})

test('deux étapes gardées, la récupération enregistrée, puis appli arrêtée : la remise part à la connexion', async () => {
  const delivery = fakeDelivery([mission('c1', 'ACCEPTED')])
  const goodfood = await openApp({ ...overNetwork(delivery), [COMPLETE]: [networkDown, delivery[COMPLETE]] }, OF_COURSE_1)
  isNetworkCut = true
  await press('Commande récupérée')
  await press('Commande livrée')
  isNetworkCut = false
  await wait(RETRY_MS)
  expect(goodfood.calls(COMPLETE)).toHaveLength(1)
  cleanup()

  launchApp()
  await act(() => signIn())
  expect(goodfood.calls(COMPLETE)).toHaveLength(2)
})

test('Keycloak met fin à la connexion pendant la remise : elle part dès que le livreur revient', async () => {
  const delivery = fakeDelivery([mission('c1', 'IN_TRANSIT')])
  const goodfood = await openApp(
    { ...delivery, [COMPLETE]: [problem(401), delivery[COMPLETE]], [TOKEN]: refusedByKeycloak },
    OF_COURSE_1,
  )
  await press('Commande livrée')
  expectTitle('Espace livreur')
  await wait(3 * RETRY_MS)
  expect(goodfood.calls(COMPLETE)).toHaveLength(1)
  await act(() => signIn())
  expect(goodfood.calls(COMPLETE)).toHaveLength(2)
  expectTitle('Course terminée')
})

test('le téléphone ne garde que le livreur, la course et l’action', async () => {
  await openApp({ ...fakeDelivery([mission('c1', 'IN_TRANSIT')]), [COMPLETE]: networkDown }, OF_COURSE_1)
  await press('Commande livrée')
  const kept = Object.values(localStorage).map((value) => JSON.parse(value))
  expect(kept).toEqual([[{ courierId: 'livreur-1', missionId: 'c1', action: 'confirmDelivery' }]])
  expect(sessionStorage).toHaveLength(0)
})

test.each([
  ['après la fin de la connexion du premier', () => userManager.removeUser()],
  ['à la place du premier, encore connecté', async () => {}],
])('un autre livreur se connecte, %s : l’étape du premier l’attend, et ne retient pas le second', async (_, firstLeaves) => {
  const goodfood = await openApp(overNetwork(fakeDelivery([mission('c1', 'IN_TRANSIT')])), OF_COURSE_1)
  isNetworkCut = true
  await press('Commande livrée')
  await act(firstLeaves)
  isNetworkCut = false
  const sentByFirst = goodfood.calls(COMPLETE).length

  await act(() => signIn('jeton-2', 'livreur-2'))
  await follow('Retour aux courses')
  await wait(2 * RETRY_MS)
  expect(goodfood.calls(COMPLETE)).toHaveLength(sentByFirst)
  expect(signOutButton()).toBeEnabled()

  await act(() => userManager.removeUser())
  await act(() => signIn('jeton-3', 'livreur-1'))
  expect(goodfood.calls(COMPLETE).slice(sentByFirst)).toMatchObject([{ token: 'Bearer jeton-3' }])
})

test('une réponse arrive après le départ du livreur, avec le jeton du suivant : son étape n’est pas perdue', async () => {
  let refuseLate = () => {}
  const lateRefusal: Reply = () => new Promise((resolve) => (refuseLate = () => resolve(new Response('', { status: 401 }))))
  const notHis = problem(403, 'NOT_ASSIGNED_COURIER')
  const goodfood = await openApp({ ...fakeDelivery([mission('c1', 'IN_TRANSIT')]), [COMPLETE]: [lateRefusal, notHis] }, OF_COURSE_1)
  await press('Commande livrée')
  await act(() => userManager.removeUser())
  await act(() => signIn('jeton-2', 'livreur-2'))
  await act(async () => refuseLate())
  expect(goodfood.calls(COMPLETE)).toMatchObject([{ token: 'Bearer jeton-1' }, { token: 'Bearer jeton-2' }])
  expect(pendingConfirmationsOf('livreur-1')).toHaveLength(1)
})

test.each([
  [404, 'DELIVERY_NOT_FOUND', 'Cette course n’existe plus.'],
  [409, 'INVALID_TRANSITION', 'GoodFood a refusé cette action.'],
])('Delivery refuse la remise (%i) : elle n’est plus renvoyée, et le livreur l’apprend', async (status, code, reason) => {
  const goodfood = await openApp({ ...fakeDelivery([mission('c1', 'IN_TRANSIT')]), [COMPLETE]: problem(status, code) }, OF_COURSE_1)
  await press('Commande livrée')
  expect(screen.getByText(reason)).toBeInTheDocument()
  // Relue aussitôt : la course a pu changer sans que l'appli le sache.
  expect(goodfood.calls(MINE)).toHaveLength(2)
  expect(screen.getByRole('button', { name: 'Commande livrée' })).toBeEnabled()
  expect(stepsDone()).toBe(2)
  await wait(3 * RETRY_MS)
  expect(goodfood.calls(COMPLETE)).toHaveLength(1)
  expect(pendingConfirmationsOf('livreur-1')).toEqual([])

  await follow('Retour aux courses')
  expect(screen.getByText(`Votre livraison n’a pas été enregistrée. ${reason}`)).toBeInTheDocument()
  await press('OK')
  expect(screen.queryByText(/n’a pas été enregistrée/)).not.toBeInTheDocument()
})

test('nouvel appui après un refus : le message disparaît', async () => {
  const refusal = problem(409, 'INVALID_TRANSITION')
  await openApp({ ...fakeDelivery([mission('c1', 'IN_TRANSIT')]), [COMPLETE]: [refusal, networkDown] }, OF_COURSE_1)
  await press('Commande livrée')
  expect(screen.getByText('GoodFood a refusé cette action.')).toBeInTheDocument()
  await press('Commande livrée')
  expect(screen.queryByText('GoodFood a refusé cette action.')).not.toBeInTheDocument()
})

test('une étape refusée ne bloque pas la suivante', async () => {
  const delivery = fakeDelivery([mission('c1', 'ACCEPTED'), mission('c2', 'IN_TRANSIT', '41 rue Colbert')])
  await openApp(overNetwork({ ...delivery, [PICKUP]: problem(409, 'INVALID_TRANSITION') }), OF_COURSE_1)
  isNetworkCut = true
  await press('Commande récupérée')
  await follow('Retour aux courses')
  await follow(/41 rue Colbert/)
  await press('Commande livrée')
  isNetworkCut = false
  await wait(RETRY_MS)
  expectTitle('Course terminée')
  await follow('Voir les courses')
  expect(screen.getByText(/^Votre récupération n’a pas été enregistrée/)).toBeInTheDocument()
  expect(screen.getByText('À récupérer')).toBeInTheDocument()
})

test('deux remises sans réseau : chaque course dit où elle en est, et chacune a son écran de fin', async () => {
  await openApp(overNetwork(fakeDelivery([mission('c1', 'IN_TRANSIT'), mission('c2', 'IN_TRANSIT', '41 rue Colbert')])))
  isNetworkCut = true
  for (const street of [/41 rue Colbert/, /8 rue des Stations/]) {
    await follow(street)
    await press('Commande livrée')
    await follow('Retour aux courses')
  }
  expect(screen.getAllByText('En attente d’envoi')).toHaveLength(2)

  // Le livreur regarde la course dont la réponse arrive en premier : la réponse de l'autre ne ferme pas cet écran.
  await follow(/41 rue Colbert/)
  isNetworkCut = false
  await wait(RETRY_MS)
  expect(pendingConfirmationsOf('livreur-1')).toEqual([])
  expectTitle('Course terminée')
  await follow('Voir les courses')
  expect(screen.getByText(/Aucune course pour l’instant/)).toBeInTheDocument()
})

test('deux courses en attente : le message de chacune parle de sa propre étape', async () => {
  await openApp(overNetwork(fakeDelivery([mission('c1', 'ACCEPTED'), mission('c2', 'IN_TRANSIT', '41 rue Colbert')])), OF_COURSE_1)
  isNetworkCut = true
  await press('Commande récupérée')
  await follow('Retour aux courses')
  await follow(/41 rue Colbert/)
  await press('Commande livrée')
  expect(screen.getByText(/La livraison est notée/)).toBeInTheDocument()
  await follow('Retour aux courses')
  await follow(/8 rue des Stations/)
  expect(screen.getByText(/La récupération est notée/)).toBeInTheDocument()
})

test('accepter n’est jamais gardé : la demande ne repart pas toute seule', async () => {
  const accept = actionOn('c1', 'accept')
  const goodfood = await openApp({ ...fakeDelivery([mission('c1')]), [accept]: networkDown }, OF_COURSE_1)
  await press('Accepter la course')
  expect(screen.getByText(/GoodFood ne répond pas/)).toBeInTheDocument()
  await wait(3 * RETRY_MS)
  expect(goodfood.calls(accept)).toHaveLength(1)
  expect(localStorage).toHaveLength(0)
})

test('se déconnecter attend que la remise soit partie, et le menu dit pourquoi', async () => {
  const delivery = fakeDelivery([mission('c1', 'IN_TRANSIT')])
  const sessionClosed: Reply = () => new Response('', { status: 200 })
  const goodfood = await openApp(overNetwork({ ...delivery, [REVOCATION]: sessionClosed }), OF_COURSE_1)
  isNetworkCut = true
  await press('Commande livrée')
  await follow('Retour aux courses')
  expect(signOutButton()).toBeDisabled()
  expect(screen.getByText(/attend d’être envoyée/)).toBeInTheDocument()

  isNetworkCut = false
  await wait(RETRY_MS)
  expect(screen.queryByText(/attend d’être envoyée/)).not.toBeInTheDocument()
  await act(async () => fireEvent.click(signOutButton()!))
  await wait(0)
  expectTitle('Espace livreur')
  expect(goodfood.calls(REVOCATION)).toHaveLength(1)
})

test('l’écran sans réseau est accessible', async () => {
  // axe a besoin d'un vrai chronomètre.
  vi.useRealTimers()
  vi.useFakeTimers({ toFake: ['performance'] })
  await openApp({ ...fakeDelivery([mission('c1', 'IN_TRANSIT')]), [COMPLETE]: networkDown }, OF_COURSE_1)
  act(() => void vi.advanceTimersByTime(1_000))
  fireEvent.click(await screen.findByRole('button', { name: 'Commande livrée' }))
  await screen.findByText(/Pas de réseau/)
  await expectAccessible()
})
