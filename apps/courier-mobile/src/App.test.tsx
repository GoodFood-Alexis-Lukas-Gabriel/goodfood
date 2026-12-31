import { Geolocation, type PermissionStatus, type WatchPositionCallback } from '@capacitor/geolocation'
import { act, fireEvent, render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import axe from 'axe-core'
import { MemoryRouter } from 'react-router'
import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import { App } from './App'
import { RESPONSE_TIME_LIMIT_MS } from './api/timeLimit'
import { AuthProvider } from './auth/AuthProvider'
import { userManager } from './auth/userManager'
import { actionOn, alreadyAccepted, AVAILABLE, fakeDelivery, MINE, mission, routeOf } from './test/delivery'
import { json, networkDown, noAnswer, problem, refusedByKeycloak, signIn, stubGoodFood, TOKEN, type Reply } from './test/goodfood'

vi.mock('@capacitor/browser', () => ({ Browser: { open: vi.fn() } }))
vi.mock('@capacitor/app', () => ({
  App: { addListener: async () => ({ remove: async () => {} }), getLaunchUrl: async () => undefined },
}))
vi.mock('@capacitor/geolocation', () => ({
  Geolocation: { checkPermissions: vi.fn(), requestPermissions: vi.fn(), watchPosition: vi.fn(), clearWatch: async () => {} },
}))

const REFRESH_MS = 5_000
const inLille = { longitude: 3.0614, latitude: 50.634 }
const inMontpellier = { longitude: 3.8767, latitude: 43.6108 }
/** Dans l'image des rues, mais à gauche de la partie que l'écran montre. */
const westOfTheMap = { longitude: 3.04, latitude: 50.634 }

let tellApp: WatchPositionCallback = () => {}
const phoneIsAt = (coords: { longitude: number; latitude: number }) =>
  act(async () => tellApp({ timestamp: Date.now(), coords } as Parameters<WatchPositionCallback>[0]))
const phoneAnswers = (status: Partial<PermissionStatus>) =>
  vi.mocked(Geolocation.checkPermissions).mockResolvedValue({ location: 'granted', coarseLocation: 'granted', ...status })

async function openApp(routes: Record<string, Reply | Reply[]>, { at = '/' } = {}) {
  const goodfood = stubGoodFood(routes)
  render(
    <MemoryRouter initialEntries={[at]}>
      <AuthProvider>
        <App />
      </AuthProvider>
    </MemoryRouter>,
  )
  await act(() => signIn())
  return goodfood
}

/** Un bouton ignore les appuis pendant sa première seconde (useHasSettled). */
const letButtonSettle = () => act(() => void vi.advanceTimersByTime(1_000))
const pressAtOnce = (name: string | RegExp) => userEvent.click(screen.getByRole('button', { name }))
const press = (name: string | RegExp) => {
  letButtonSettle()
  return pressAtOnce(name)
}
const heading = (name: string) => screen.findByRole('heading', { name })

// jsdom ne dessine pas la page : les contrastes se contrôlent dans un vrai navigateur.
async function expectAccessible() {
  const { violations } = await axe.run(document.body, { rules: { 'color-contrast': { enabled: false } } })
  expect(violations.map(({ id, nodes }) => `${id} : ${nodes.map(({ html }) => html).join(' ')}`)).toEqual([])
}

beforeEach(() => {
  // Seul le chronomètre est simulé : les réponses et les écrans arrivent à leur rythme.
  vi.useFakeTimers({ toFake: ['performance'] })
  phoneAnswers({})
  vi.mocked(Geolocation.requestPermissions).mockResolvedValue({ location: 'prompt-with-rationale', coarseLocation: 'prompt-with-rationale' })
  vi.mocked(Geolocation.watchPosition).mockImplementation(async (_options, callback) => {
    tellApp = callback
    return 'ecoute'
  })
})
afterEach(async () => {
  vi.useRealTimers()
  await act(() => userManager.removeUser())
  vi.unstubAllGlobals()
})

test('une course, de la liste à la remise', async () => {
  const goodfood = await openApp(fakeDelivery([mission('c1'), mission('c2', 'AVAILABLE', '41 rue Colbert')]))

  expect(await screen.findAllByRole('listitem')).toHaveLength(2)
  await expectAccessible()
  await userEvent.click(screen.getByRole('link', { name: /41 rue Colbert/ }))

  await heading('Course')
  expect(screen.getByText('41 rue Colbert, 59000 Lille')).toBeInTheDocument()
  expect(screen.getByText(/une fois la course acceptée/)).toBeInTheDocument()
  expect(screen.queryByText(/digicode 45A/)).not.toBeInTheDocument()
  await expectAccessible()
  await press('Accepter la course')

  await heading('Allez au restaurant')
  expect(screen.getByText('12 rue Faidherbe, Lille')).toBeInTheDocument()
  await phoneIsAt(inLille)
  expect(await screen.findByText('Position envoyée')).toBeInTheDocument()
  expect(await screen.findByRole('img', { name: 'Carte : vous et votre trajet' })).toBeInTheDocument()
  expect(document.querySelector('polyline.route')).toHaveAttribute('points', expect.stringMatching(/^\d+,\d+ \d+,\d+$/))
  await expectAccessible()
  await press('Commande récupérée')

  await heading('Livrez la commande')
  expect(screen.getByText('2ᵉ étage, digicode 45A')).toBeInTheDocument()
  await press('Commande livrée')

  await heading('Course terminée')
  await expectAccessible()
  letButtonSettle()
  await userEvent.click(screen.getByRole('link', { name: 'Voir les courses' }))

  expect(await screen.findAllByRole('listitem')).toHaveLength(1)
  expect(screen.queryByText('41 rue Colbert, Lille')).not.toBeInTheDocument()
  expect(goodfood.calls(actionOn('c1', 'accept'))).toHaveLength(0)
})

test('aucune course : la liste le dit', async () => {
  await openApp(fakeDelivery([]))
  expect(await screen.findByText(/Aucune course pour l’instant/)).toBeInTheDocument()
  expect(screen.queryByRole('heading', { name: 'En cours' })).not.toBeInTheDocument()
})

test('plusieurs courses en cours : chacune dit ce qui reste à faire, et reçoit la position depuis la liste', async () => {
  const goodfood = await openApp(fakeDelivery([mission('c1', 'ACCEPTED'), mission('c2', 'IN_TRANSIT')]))
  const [first, second] = await screen.findAllByRole('listitem')
  expect(within(first).getByText('À récupérer')).toBeInTheDocument()
  expect(within(second).getByText('À livrer')).toBeInTheDocument()
  await phoneIsAt(inLille)
  expect(goodfood.calls(actionOn('c1', 'positions'))).toHaveLength(1)
  expect(goodfood.calls(actionOn('c2', 'positions'))).toHaveLength(1)
})

test('course prise entre-temps par un autre livreur : l’appli le dit, même quand la course quitte la liste', async () => {
  await openApp(
    { ...fakeDelivery([mission('c1')]), [actionOn('c1', 'accept')]: alreadyAccepted, [AVAILABLE]: [json([mission('c1')]), json([])] },
    { at: '/courses/c1' },
  )
  await heading('Adresse de livraison')
  await press('Accepter la course')
  expect(await screen.findByText('Un autre livreur a déjà pris cette course.')).toBeInTheDocument()
  expect(screen.queryByRole('button', { name: 'Accepter la course' })).not.toBeInTheDocument()
  await userEvent.click(screen.getByRole('link', { name: 'Retour aux courses' }))
  expect(await screen.findByText(/Aucune course pour l’instant/)).toBeInTheDocument()
})

test('course ouverte puis disparue de la liste', async () => {
  await openApp(fakeDelivery([]), { at: '/courses/c1' })
  expect(await screen.findByText('Cette course n’est plus dans la liste.')).toBeInTheDocument()
})

test('pendant l’envoi, le bouton ne répond plus : une seule demande part', async () => {
  const goodfood = await openApp({ ...fakeDelivery([mission('c1')]), [actionOn('c1', 'accept')]: noAnswer }, { at: '/courses/c1' })
  await heading('Adresse de livraison')
  await press('Accepter la course')
  expect(screen.getByRole('button', { name: 'Envoi…' })).toBeDisabled()
  await press('Envoi…')
  expect(goodfood.calls(actionOn('c1', 'accept'))).toHaveLength(1)
})

test.each([
  ['réseau coupé', networkDown],
  ['Delivery en panne', problem(503, 'DATABASE_UNAVAILABLE')],
])('%s pendant une action : l’appli le dit, et un second appui la termine', async (_, failure) => {
  const delivery = fakeDelivery([mission('c1', 'IN_TRANSIT')])
  const complete = delivery[actionOn('c1', 'complete')]
  await openApp({ ...delivery, [actionOn('c1', 'complete')]: [failure, complete] }, { at: '/courses/c1' })
  await heading('Livrez la commande')
  await press('Commande livrée')
  expect(await screen.findByText(/GoodFood ne répond pas/)).toBeInTheDocument()
  await press('Commande livrée')
  await heading('Course terminée')
})

test('nouvel essai après un échec : le message disparaît pendant l’envoi', async () => {
  const delivery = fakeDelivery([mission('c1')])
  await openApp({ ...delivery, [actionOn('c1', 'accept')]: [networkDown, noAnswer] }, { at: '/courses/c1' })
  await heading('Adresse de livraison')
  await press('Accepter la course')
  expect(await screen.findByText(/GoodFood ne répond pas/)).toBeInTheDocument()
  await press('Accepter la course')
  expect(screen.queryByText(/GoodFood ne répond pas/)).not.toBeInTheDocument()
})

test('double appui sur « Commande récupérée » : la remise n’est pas confirmée avec', async () => {
  const goodfood = await openApp(fakeDelivery([mission('c1', 'ACCEPTED')]), { at: '/courses/c1' })
  await heading('Allez au restaurant')
  await press('Commande récupérée')
  await heading('Livrez la commande')
  await pressAtOnce('Commande livrée')
  expect(goodfood.calls(actionOn('c1', 'complete'))).toHaveLength(0)
  expect(screen.getByRole('heading', { name: 'Livrez la commande' })).toBeInTheDocument()
})

test('double appui sur « Commande livrée » : l’écran de fin reste', async () => {
  await openApp(fakeDelivery([mission('c1', 'IN_TRANSIT')]), { at: '/courses/c1' })
  await heading('Livrez la commande')
  await press('Commande livrée')
  await heading('Course terminée')
  await userEvent.click(screen.getByRole('link', { name: 'Voir les courses' }))
  expect(screen.getByRole('heading', { name: 'Course terminée' })).toBeInTheDocument()
})

test('course acceptée : l’écran change sans attendre la relecture de la liste', async () => {
  const delivery = fakeDelivery([mission('c1')])
  await openApp({ ...delivery, [AVAILABLE]: [delivery[AVAILABLE], noAnswer] }, { at: '/courses/c1' })
  await heading('Adresse de livraison')
  await press('Accepter la course')
  expect(await heading('Allez au restaurant')).toBeInTheDocument()
})

test('course disparue pendant une panne : l’appli ne propose pas de réessayer', async () => {
  await openApp(
    { ...fakeDelivery([mission('c1')]), [actionOn('c1', 'accept')]: networkDown, [AVAILABLE]: [json([mission('c1')]), json([])] },
    { at: '/courses/c1' },
  )
  await heading('Adresse de livraison')
  await press('Accepter la course')
  expect(await screen.findByText('Cette course n’est plus dans la liste.')).toBeInTheDocument()
})

test('deux remises à la suite, la première sans réponse : chacune a son écran de fin', async () => {
  const delivery = fakeDelivery([mission('c1', 'IN_TRANSIT'), mission('c2', 'IN_TRANSIT', '41 rue Colbert')])
  const answerLost: Reply = () => {
    void delivery[actionOn('c1', 'complete')]()
    return networkDown()
  }
  await openApp({ ...delivery, [actionOn('c1', 'complete')]: answerLost })
  for (const street of [/8 rue des Stations/, /41 rue Colbert/]) {
    await userEvent.click(await screen.findByRole('link', { name: street }))
    await heading('Livrez la commande')
    await press('Commande livrée')
    await heading('Course terminée')
    // La relecture qui suit la remise est arrivée : l'écran de fin est toujours là.
    await act(async () => {})
    expect(screen.getByRole('heading', { name: 'Course terminée' })).toBeInTheDocument()
    letButtonSettle()
    await userEvent.click(screen.getByRole('link', { name: 'Voir les courses' }))
  }
})

test.each([
  ['AVAILABLE', 'accept', 'Accepter la course', 'Allez au restaurant'],
  ['ACCEPTED', 'pickup', 'Commande récupérée', 'Livrez la commande'],
  ['IN_TRANSIT', 'complete', 'Commande livrée', 'Course terminée'],
] as const)('%s : Delivery reçoit l’action mais sa réponse se perd, et l’appli passe quand même à la suite', async (status, step, button, nextTitle) => {
  const delivery = fakeDelivery([mission('c1', status)])
  const answerLost: Reply = () => {
    void delivery[actionOn('c1', step)]()
    return networkDown()
  }
  await openApp({ ...delivery, [actionOn('c1', step)]: answerLost }, { at: '/courses/c1' })
  await screen.findByRole('button', { name: button })
  await press(button)
  await heading(nextTitle)
  expect(screen.queryByText(/GoodFood ne répond pas/)).not.toBeInTheDocument()
})

test('Delivery refuse la remise : la course ne passe pas pour terminée', async () => {
  const delivery = fakeDelivery([mission('c1', 'IN_TRANSIT')])
  const refusal = problem(403, 'NOT_ASSIGNED_COURIER')
  await openApp(
    { ...delivery, [actionOn('c1', 'complete')]: refusal, [MINE]: [delivery[MINE], json([])] },
    { at: '/courses/c1' },
  )
  await heading('Livrez la commande')
  await press('Commande livrée')
  expect(await screen.findByText('GoodFood a refusé cette action.')).toBeInTheDocument()
  expect(screen.queryByRole('heading', { name: 'Course terminée' })).not.toBeInTheDocument()
})

test('la liste est relue toute seule, mais pas quand l’appli est cachée', async () => {
  vi.useFakeTimers()
  const goodfood = await openApp(fakeDelivery([]))
  const wait = (milliseconds: number) => act(() => vi.advanceTimersByTimeAsync(milliseconds))
  await wait(REFRESH_MS)
  expect(goodfood.calls(AVAILABLE)).toHaveLength(2)

  const hidden = vi.spyOn(document, 'hidden', 'get').mockReturnValue(true)
  await wait(3 * REFRESH_MS)
  expect(goodfood.calls(AVAILABLE)).toHaveLength(2)

  hidden.mockRestore()
  await act(async () => fireEvent(document, new Event('visibilitychange')))
  expect(goodfood.calls(AVAILABLE)).toHaveLength(3)
})

test('course livrée : l’écran de fin reste après les relectures, jusqu’à « Voir les courses »', async () => {
  vi.useFakeTimers()
  await openApp(fakeDelivery([mission('c1', 'IN_TRANSIT')]), { at: '/courses/c1' })
  letButtonSettle()
  await act(async () => fireEvent.click(screen.getByRole('button', { name: 'Commande livrée' })))
  await act(() => vi.advanceTimersByTimeAsync(3 * REFRESH_MS))
  expect(screen.getByRole('heading', { name: 'Course terminée' })).toBeInTheDocument()
})

test('une liste lue avant une action et reçue après ne fait pas revenir l’écran en arrière', async () => {
  vi.useFakeTimers()
  const delivery = fakeDelivery([mission('c1')])
  let answerLateRead = () => {}
  const lateRead: Reply = () => new Promise((resolve) => (answerLateRead = () => resolve(Response.json([mission('c1')]))))
  await openApp({ ...delivery, [AVAILABLE]: [delivery[AVAILABLE], lateRead, delivery[AVAILABLE]] }, { at: '/courses/c1' })
  await act(() => vi.advanceTimersByTimeAsync(REFRESH_MS))
  await act(async () => fireEvent.click(screen.getByRole('button', { name: 'Accepter la course' })))
  await act(async () => answerLateRead())
  expect(screen.getByRole('heading', { name: 'Allez au restaurant' })).toBeInTheDocument()
})

test('GoodFood ne répond plus : la dernière liste reste, et l’appli le dit', async () => {
  vi.useFakeTimers()
  await openApp({ [AVAILABLE]: [json([mission('c1')]), networkDown], [MINE]: json([]) })
  expect(screen.queryByRole('status')).not.toBeInTheDocument()
  await act(() => vi.advanceTimersByTimeAsync(REFRESH_MS))
  expect(screen.getByRole('status')).toHaveTextContent('GoodFood ne répond pas')
  expect(screen.getAllByRole('listitem')).toHaveLength(1)
})

const slowly = (reply: Reply, seconds: number): Reply => () => new Promise((resolve) => setTimeout(() => resolve(reply()), seconds * 1000))

test('GoodFood met plus de 5 secondes à répondre : la liste s’affiche quand même', async () => {
  vi.useFakeTimers()
  await openApp({ [AVAILABLE]: slowly(json([mission('c1')]), 6), [MINE]: slowly(json([]), 6) })
  await act(() => vi.advanceTimersByTimeAsync(6_000))
  expect(screen.getAllByRole('listitem')).toHaveLength(1)
})

test.each([
  ['la liste', '/'],
  ['une course', '/courses/c1'],
])('ouvrir %s quand GoodFood reste muet : l’appli le dit, puis se rattrape', async (_, at) => {
  vi.useFakeTimers()
  await openApp({ [AVAILABLE]: [noAnswer, noAnswer, json([mission('c1')])], [MINE]: json([]) }, { at })
  expect(screen.getByText(/^Chargement/)).toBeInTheDocument()
  await act(() => vi.advanceTimersByTimeAsync(RESPONSE_TIME_LIMIT_MS))
  expect(screen.getByRole('status')).toHaveTextContent('GoodFood ne répond pas')
  await act(() => vi.advanceTimersByTimeAsync(RESPONSE_TIME_LIMIT_MS + REFRESH_MS))
  expect(screen.queryByText(/GoodFood ne répond pas/)).not.toBeInTheDocument()
  expect(screen.getByText(/8 rue des Stations/)).toBeInTheDocument()
})

test('Delivery en panne : le livreur n’est pas pris pour un client', async () => {
  await openApp({ [AVAILABLE]: problem(503), [MINE]: problem(503) })
  expect(await screen.findByText(/GoodFood ne répond pas/)).toBeInTheDocument()
  expect(screen.queryByText(/n’est pas celui d’un livreur/)).not.toBeInTheDocument()
})

test('compte qui n’est pas celui d’un livreur : l’appli le dit, et laisse se déconnecter', async () => {
  const forbidden = problem(403, 'ROLE_NOT_ALLOWED')
  await openApp({ [AVAILABLE]: forbidden, [MINE]: forbidden })
  expect(await screen.findByText(/n’est pas celui d’un livreur/)).toBeInTheDocument()
  await expectAccessible()
  expect(screen.getByRole('button', { name: 'Mon compte' })).toBeInTheDocument()
})

test('Keycloak refuse de renouveler le jeton : retour à la connexion, avec la raison', async () => {
  await openApp({ [AVAILABLE]: problem(401), [MINE]: problem(401), [TOKEN]: refusedByKeycloak })
  await heading('Espace livreur')
  expect(screen.getByRole('status')).toHaveTextContent('Votre connexion est terminée')
  await expectAccessible()
})

test('déconnexion refusée sans réseau : le menu dit pourquoi', async () => {
  await openApp(fakeDelivery([]))
  // jsdom ne sait pas ouvrir un menu `popover` : le bouton y est déjà, mais caché aux lecteurs d'écran.
  await userEvent.click(await screen.findByText('Se déconnecter'))
  expect(await screen.findByText(/réessayez avec du réseau/)).toBeInTheDocument()
})

test('le trajet est redemandé tant que Delivery ne l’a pas donné', async () => {
  vi.useFakeTimers()
  const delivery = fakeDelivery([mission('c1', 'ACCEPTED')])
  const goodfood = await openApp({ ...delivery, [routeOf('c1')]: [networkDown, delivery[routeOf('c1')]] }, { at: '/courses/c1' })
  expect(document.querySelector('.marker')).not.toBeInTheDocument()
  await act(() => vi.advanceTimersByTimeAsync(4 * REFRESH_MS))
  expect(goodfood.calls(routeOf('c1'))).toHaveLength(2)
  expect(document.querySelectorAll('.marker')).toHaveLength(2)
})

test('position refusée : le livreur sait que le client ne le voit pas, et peut l’autoriser', async () => {
  phoneAnswers({ location: 'prompt', coarseLocation: 'prompt' })
  await openApp(fakeDelivery([mission('c1', 'ACCEPTED')]), { at: '/courses/c1' })
  expect(await screen.findByText(/la position est coupée/)).toBeInTheDocument()
  await expectAccessible()

  vi.mocked(Geolocation.requestPermissions).mockResolvedValue({ location: 'granted', coarseLocation: 'granted' })
  await press('Autoriser')
  await phoneIsAt(inLille)
  expect(await screen.findByText('Position envoyée')).toBeInTheDocument()
  expect(screen.queryByText(/la position est coupée/)).not.toBeInTheDocument()
})

test('position refusée pour de bon : Android ne pose plus la question, l’appli montre les réglages', async () => {
  phoneAnswers({ location: 'denied', coarseLocation: 'denied' })
  vi.mocked(Geolocation.requestPermissions).mockResolvedValue({ location: 'denied', coarseLocation: 'denied' })
  await openApp(fakeDelivery([mission('c1', 'ACCEPTED')]), { at: '/courses/c1' })
  expect(await screen.findByText(/dans les réglages d’Android/)).toBeInTheDocument()
  expect(screen.queryByRole('button', { name: 'Autoriser' })).not.toBeInTheDocument()
})

test.each([
  ['loin de Lille', inMontpellier],
  ['juste à côté du cadre', westOfTheMap],
])('livreur hors de la carte, %s : sa position part quand même, et la course continue', async (_, place) => {
  await openApp(fakeDelivery([mission('c1', 'ACCEPTED')]), { at: '/courses/c1' })
  await heading('Allez au restaurant')
  await phoneIsAt(place)
  expect(await screen.findByText(/en dehors de la carte. Votre position est bien envoyée/)).toBeInTheDocument()
  expect(screen.getByRole('img', { name: 'Carte : votre trajet' })).toBeInTheDocument()
  expect(screen.getByRole('button', { name: 'Commande récupérée' })).toBeEnabled()
})

test.each([
  ['sur la carte', inLille],
  ['hors de la carte', westOfTheMap],
])('position qui ne part pas, %s : l’appli ne dit pas qu’elle est envoyée', async (_, place) => {
  const goodfood = await openApp(
    { ...fakeDelivery([mission('c1', 'ACCEPTED')]), [actionOn('c1', 'positions')]: networkDown },
    { at: '/courses/c1' },
  )
  await heading('Allez au restaurant')
  await phoneIsAt(place)
  expect(goodfood.calls(actionOn('c1', 'positions'))).toHaveLength(1)
  expect(screen.queryByText(/envoyée/)).not.toBeInTheDocument()
})
