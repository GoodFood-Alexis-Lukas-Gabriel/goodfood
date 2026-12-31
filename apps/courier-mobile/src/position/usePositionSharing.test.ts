import { Geolocation, type PermissionStatus, type Position as PhonePosition, type WatchPositionCallback } from '@capacitor/geolocation'
import { act, renderHook } from '@testing-library/react'
import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import { networkDown, problem, signIn, stubGoodFood, type Reply } from '../test/goodfood'
import { usePositionSharing } from './usePositionSharing'
import { POSITION_INTERVAL_MS, SILENCE_LIMIT_MS } from './watchPhonePosition'

vi.mock('@capacitor/geolocation', () => ({
  Geolocation: { checkPermissions: vi.fn(), requestPermissions: vi.fn(), watchPosition: vi.fn(), clearWatch: vi.fn() },
}))

const allowed: PermissionStatus = { location: 'granted', coarseLocation: 'granted' }
const notAskedYet: PermissionStatus = { location: 'prompt', coarseLocation: 'prompt' }
const refused: PermissionStatus = { location: 'prompt-with-rationale', coarseLocation: 'prompt-with-rationale' }
const blocked: PermissionStatus = { location: 'denied', coarseLocation: 'denied' }
const approximateOnly: PermissionStatus = { location: 'prompt-with-rationale', coarseLocation: 'granted' }
const locationIsOff = { code: 'OS-PLUG-GLOC-0007' }

const sendTo = (missionId: string) => `POST /delivery/deliveries/${missionId}/positions`
const received: Reply = () => new Response(null, { status: 204 })

let tellApp: WatchPositionCallback
const watches = () => vi.mocked(Geolocation.watchPosition).mock.calls.length

/** Le GPS donne une position. Les secondes servent à reconnaître laquelle est partie. */
const phoneMovesAt = (second: number) =>
  act(async () => {
    const timestamp = Date.UTC(2026, 11, 30, 12, 0, second)
    tellApp({ timestamp, coords: { longitude: 3.06, latitude: 50.63 } } as PhonePosition)
    await vi.advanceTimersByTimeAsync(0)
  })
const wait = (milliseconds: number) => act(() => vi.advanceTimersByTimeAsync(milliseconds))

async function deliver(missionIds: string[]) {
  const hook = renderHook((ids: string[]) => usePositionSharing(ids), { initialProps: missionIds })
  await wait(0)
  return hook
}

beforeEach(async () => {
  vi.useFakeTimers()
  vi.clearAllMocks()
  vi.mocked(Geolocation.checkPermissions).mockResolvedValue(allowed)
  vi.mocked(Geolocation.watchPosition).mockImplementation(async (_options, callback) => {
    tellApp = callback
    return `ecoute-${watches()}`
  })
  // Le plugin ne connaît plus une écoute qu'il a arrêtée lui-même : l'appli ne doit pas en souffrir.
  vi.mocked(Geolocation.clearWatch).mockRejectedValue({ code: 'OS-PLUG-GLOC-0012' })
  await signIn()
})
afterEach(() => {
  vi.useRealTimers()
  vi.unstubAllGlobals()
})

test('envoie la position avec l’heure du relevé, pas celle de l’envoi', async () => {
  const goodfood = stubGoodFood({ [sendTo('c1')]: received })
  const { result } = await deliver(['c1'])
  await phoneMovesAt(7)
  const position = { longitude: 3.06, latitude: 50.63, recordedAt: '2026-12-30T12:00:07.000Z' }
  expect(JSON.parse(String(goodfood.calls(sendTo('c1'))[0].body))).toEqual(position)
  expect(result.current).toMatchObject({ position, isShared: true, problem: null })
})

test('deux courses en cours : les deux clients voient le livreur', async () => {
  const goodfood = stubGoodFood({ [sendTo('c1')]: received, [sendTo('c2')]: received })
  await deliver(['c1', 'c2'])
  await phoneMovesAt(0)
  expect(goodfood.routes()).toEqual([sendTo('c1'), sendTo('c2')])
})

test('deux courses en cours, une position refusée : l’appli ne dit pas que tout est envoyé', async () => {
  stubGoodFood({ [sendTo('c1')]: received, [sendTo('c2')]: networkDown })
  const { result } = await deliver(['c1', 'c2'])
  await phoneMovesAt(0)
  expect(result.current.isShared).toBe(false)
})

test('demande au téléphone sa position précise, toutes les 5 secondes', async () => {
  await deliver(['c1'])
  const expected = expect.objectContaining({ enableHighAccuracy: true, interval: 5_000 })
  expect(Geolocation.watchPosition).toHaveBeenCalledWith(expected, expect.any(Function))
})

test('sans course en cours, le GPS reste coupé', async () => {
  await deliver([])
  expect(watches()).toBe(0)
})

test('course remise : le GPS s’arrête, et plus rien ne part', async () => {
  const goodfood = stubGoodFood({ [sendTo('c1')]: received })
  const { rerender, result } = await deliver(['c1'])
  await phoneMovesAt(0)
  rerender([])
  await phoneMovesAt(5)
  await wait(SILENCE_LIMIT_MS)
  expect(goodfood.calls(sendTo('c1'))).toHaveLength(1)
  expect(Geolocation.clearWatch).toHaveBeenCalledWith({ id: 'ecoute-1' })
  expect(watches()).toBe(1)
  expect(result.current).toMatchObject({ position: null, isShared: false })
})

test('course remise pendant un envoi : sa réponse arrive trop tard pour annoncer « envoyée »', async () => {
  let answer = () => {}
  const slow: Reply = () => new Promise((resolve) => (answer = () => resolve(new Response(null, { status: 204 }))))
  stubGoodFood({ [sendTo('c1')]: slow })
  const { rerender, result } = await deliver(['c1'])
  await phoneMovesAt(0)
  rerender([])
  answer()
  await wait(0)
  expect(result.current.isShared).toBe(false)
})

test('envoi lent : les positions ne s’empilent pas, la plus récente part ensuite', async () => {
  let answerFirst = () => {}
  const slow: Reply = () => new Promise((resolve) => (answerFirst = () => resolve(new Response(null, { status: 204 }))))
  const goodfood = stubGoodFood({ [sendTo('c1')]: [slow, received] })
  await deliver(['c1'])
  await phoneMovesAt(0)
  await phoneMovesAt(5)
  await phoneMovesAt(10)
  expect(goodfood.calls(sendTo('c1'))).toHaveLength(1)
  answerFirst()
  await wait(0)
  const sent = goodfood.calls(sendTo('c1')).map(({ body }) => JSON.parse(String(body)).recordedAt)
  expect(sent).toEqual(['2026-12-30T12:00:00.000Z', '2026-12-30T12:00:10.000Z'])
})

test.each([
  ['réseau coupé', networkDown],
  ['refus de Delivery', problem(409, 'INVALID_TRANSITION')],
])('%s : l’appli cesse d’annoncer que la position est envoyée', async (_, failure) => {
  stubGoodFood({ [sendTo('c1')]: [received, failure] })
  const { result } = await deliver(['c1'])
  await phoneMovesAt(0)
  for (const second of [5, 10, 15]) {
    await wait(POSITION_INTERVAL_MS)
    await phoneMovesAt(second)
  }
  expect(result.current.isShared).toBe(true)
  await wait(POSITION_INTERVAL_MS)
  expect(result.current).toMatchObject({ isShared: false, position: { recordedAt: '2026-12-30T12:00:15.000Z' } })
})

test('GPS silencieux depuis 20 secondes : l’écoute repart', async () => {
  await deliver(['c1'])
  await wait(SILENCE_LIMIT_MS - 1)
  expect(watches()).toBe(1)
  await wait(1)
  expect(watches()).toBe(2)
  expect(Geolocation.clearWatch).toHaveBeenCalledWith({ id: 'ecoute-1' })
})

test('une position reçue repousse la relance', async () => {
  stubGoodFood({ [sendTo('c1')]: received })
  await deliver(['c1'])
  await wait(SILENCE_LIMIT_MS - 1)
  await phoneMovesAt(19)
  await wait(SILENCE_LIMIT_MS - 1)
  expect(watches()).toBe(1)
})

test('l’autorisation est demandée au premier départ, puis seulement par le bouton', async () => {
  vi.mocked(Geolocation.checkPermissions).mockResolvedValue(notAskedYet)
  vi.mocked(Geolocation.requestPermissions).mockResolvedValue(refused)
  const { result } = await deliver(['c1'])
  expect(result.current.problem).toBe('refused')
  await wait(3 * SILENCE_LIMIT_MS)
  expect(Geolocation.requestPermissions).toHaveBeenCalledTimes(1)

  vi.mocked(Geolocation.requestPermissions).mockResolvedValue(allowed)
  await act(async () => result.current.askAgain())
  expect(Geolocation.requestPermissions).toHaveBeenCalledTimes(2)
  expect(watches()).toBe(1)
})

test.each([
  ['refusée pour de bon', blocked, 'blocked'],
  ['approximative seulement', approximateOnly, 'approximate-only'],
])('position %s : l’appli le dit, et n’écoute pas le GPS', async (_, answer, expected) => {
  vi.mocked(Geolocation.checkPermissions).mockResolvedValue(notAskedYet)
  vi.mocked(Geolocation.requestPermissions).mockResolvedValue(answer)
  const { result } = await deliver(['c1'])
  expect(result.current.problem).toBe(expected)
  expect(watches()).toBe(0)
})

test('localisation coupée en pleine course : l’appli le voit, puis reprend seule quand elle revient', async () => {
  stubGoodFood({ [sendTo('c1')]: received })
  const { result } = await deliver(['c1'])
  await phoneMovesAt(0)
  vi.mocked(Geolocation.checkPermissions).mockRejectedValue(locationIsOff)
  await wait(SILENCE_LIMIT_MS)
  expect(result.current).toMatchObject({ problem: 'location-off', position: null, isShared: false })

  vi.mocked(Geolocation.checkPermissions).mockResolvedValue(allowed)
  await wait(SILENCE_LIMIT_MS)
  await phoneMovesAt(40)
  expect(result.current).toMatchObject({ problem: null, isShared: true })
})

test.each([
  ['OS-PLUG-GLOC-0003', 'refused'],
  ['OS-PLUG-GLOC-0009', 'location-off'],
  ['OS-PLUG-GLOC-0010', null],
])('erreur %s du plugin : %s', async (code, expected) => {
  const { result } = await deliver(['c1'])
  await act(async () => tellApp(null, { code }))
  expect(result.current.problem).toBe(expected)
})

test('course remise pendant la question d’Android : le GPS ne démarre pas', async () => {
  let answer: (status: PermissionStatus) => void = () => {}
  vi.mocked(Geolocation.checkPermissions).mockResolvedValue(notAskedYet)
  vi.mocked(Geolocation.requestPermissions).mockReturnValue(new Promise((resolve) => (answer = resolve)))
  const { rerender } = await deliver(['c1'])
  rerender([])
  answer(allowed)
  await wait(SILENCE_LIMIT_MS)
  expect(watches()).toBe(0)
})

test('course remise pendant que le GPS démarre : il s’arrête aussitôt', async () => {
  let started: (id: string) => void = () => {}
  vi.mocked(Geolocation.watchPosition).mockReturnValue(new Promise((resolve) => (started = resolve)))
  const { rerender } = await deliver(['c1'])
  rerender([])
  started('ecoute-tardive')
  await wait(0)
  expect(Geolocation.clearWatch).toHaveBeenCalledWith({ id: 'ecoute-tardive' })
})
