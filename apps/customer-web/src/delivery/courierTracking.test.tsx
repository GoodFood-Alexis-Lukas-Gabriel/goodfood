import { act, fireEvent, screen } from '@testing-library/react'
import { Link } from 'react-router'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { Tracking } from '../api/deliveries'
import { SILENCE_LIMIT_MS } from '../api/eventStream'
import { OrderPage } from '../pages/OrderPage'
import { ROUTE, STREAM, TRACKING, route, tracking, trackingStream } from '../test/delivery'
import { renderPage, stubGateway } from '../test/render'
import { LIVE_LIMIT_MS } from './CourierPosition'
import { RECONNECT_DELAY_MS } from './useCourierTracking'

const NOW = new Date('2026-12-30T14:32:00Z')
const MAP = { name: /^Carte/ }

const order = (status: string, id = 'o1') =>
  Response.json({
    id,
    restaurantName: 'Bella Pasta',
    createdAt: '2026-12-30T14:20:00Z',
    status,
    totalAmount: 24,
    items: [],
    deliveryAddress: { street: '8 place du Théâtre', postalCode: '59800', city: 'Lille', country: 'FR' },
  })

/** L'état d'une livraison en route, avec une position relevée à l'instant. */
const onTheWay = (place = route.start): Tracking =>
  tracking('IN_TRANSIT', { ...place, recordedAt: new Date().toISOString() })

const timeOnPage = (isoDate: string) =>
  new Date(isoDate).toLocaleTimeString('fr-FR', { hour: '2-digit', minute: '2-digit' })

function openOrder(gatewayRoutes: Parameters<typeof stubGateway>[0]) {
  const gateway = stubGateway({
    '/orders/o1': order('IN_DELIVERY'),
    [TRACKING]: Response.json(tracking('PICKED_UP')),
    [ROUTE]: Response.json(route),
    ...gatewayRoutes,
  })
  const pageAndLink = (
    <>
      <Link to="/commandes/o2">Autre commande</Link>
      <OrderPage />
    </>
  )
  const page = renderPage(pageAndLink, { at: '/commandes/o1', path: '/commandes/:orderId' })
  const callsTo = (path: string) => gateway.mock.calls.filter(([url]) => url === `http://gateway.test${path}`)
  return { ...page, callsTo }
}

/** Laisse passer ce délai, et tout ce qu'il déclenche. */
const pass = (delayMs: number) => act(() => vi.advanceTimersByTimeAsync(delayMs))

beforeEach(() => {
  vi.useFakeTimers({ shouldAdvanceTime: true, now: NOW })
})

afterEach(() => {
  vi.useRealTimers()
  vi.unstubAllGlobals()
})

describe('suivi du livreur', () => {
  it('montre le livreur sur la carte, « En direct », dès sa première position', async () => {
    const stream = trackingStream()
    const { callsTo } = openOrder({ [STREAM]: stream.response })
    expect(await screen.findByText('Un livreur apporte votre commande.')).toBeInTheDocument()
    expect(screen.queryByText('En direct')).not.toBeInTheDocument()
    expect(screen.queryByRole('img', MAP)).not.toBeInTheDocument()

    await act(async () => stream.send(onTheWay()))

    expect(await screen.findByText('En direct')).toBeInTheDocument()
    expect(screen.getByText(timeOnPage(NOW.toISOString()))).toBeInTheDocument()
    expect(screen.getByRole('img', MAP)).toBeInTheDocument()
    expect(screen.getByRole('link', { name: route.attribution })).toBeInTheDocument()
    // Le jeton voyage dans l'en-tête, jamais dans l'adresse.
    const [[url, request]] = callsTo(STREAM)
    expect(request?.headers).toMatchObject({ Authorization: 'Bearer jeton' })
    expect(url).not.toContain('jeton')
  })

  it('dit qu’un livreur a accepté, avant même que la commande soit en route', async () => {
    openOrder({
      '/orders/o1': order('DELIVERY_PENDING'),
      [TRACKING]: Response.json(tracking('ACCEPTED')),
      [STREAM]: trackingStream().response,
    })

    const message = await screen.findByText('Un livreur va chercher votre commande au restaurant.')
    expect(message.closest('[aria-live="polite"]')).not.toBeNull()
  })

  it('déplace le livreur à chaque position reçue', async () => {
    const stream = trackingStream()
    openOrder({ [STREAM]: stream.response })
    const courierPlace = () => document.querySelector('.map-courier-live')?.getAttribute('cx')

    await act(async () => stream.send(onTheWay(route.start)))
    await screen.findByRole('img', MAP)
    const firstPlace = courierPlace()
    await act(async () => stream.send(onTheWay(route.destination)))

    await vi.waitFor(() => expect(Number(courierPlace())).toBeLessThan(Number(firstPlace)))
  })

  it('passe « Hors direct » quand le livreur se tait, puis revient « En direct »', async () => {
    const stream = trackingStream()
    const lastPosition = onTheWay()
    openOrder({ [STREAM]: stream.response })
    await act(async () => stream.send(lastPosition))
    await screen.findByText('En direct')

    await pass(LIVE_LIMIT_MS / 2)
    stream.keepAlive()
    await pass(LIVE_LIMIT_MS / 2 - 1000)
    expect(screen.getByText('En direct')).toBeInTheDocument()
    await pass(2000)
    expect(screen.getByText('Hors direct')).toBeInTheDocument()
    expect(document.querySelector('.map-courier-live')).toBeNull()
    expect(screen.getByText(/^Dernière position à/)).toHaveTextContent(timeOnPage(NOW.toISOString()))

    await act(async () => stream.send(onTheWay()))
    expect(await screen.findByText('En direct')).toBeInTheDocument()
  })

  it('reprend après une coupure : relit l’état, puis rouvre le flux avec le jeton le plus récent', async () => {
    const [first, second] = [trackingStream(), trackingStream()]
    const { callsTo, renewToken } = openOrder({
      [TRACKING]: [Response.json(tracking('PICKED_UP')), () => Response.json(onTheWay())],
      [STREAM]: [first.response, second.response],
    })
    await vi.waitFor(() => expect(callsTo(STREAM)).toHaveLength(1))

    await act(async () => first.cut())
    renewToken('jeton renouvelé')
    await pass(RECONNECT_DELAY_MS)

    expect(await screen.findByText('En direct')).toBeInTheDocument()
    await vi.waitFor(() => expect(callsTo(STREAM)).toHaveLength(2))
    const renewed = { Authorization: 'Bearer jeton renouvelé' }
    expect(callsTo(TRACKING)[1][1]?.headers).toMatchObject(renewed)
    expect(callsTo(STREAM)[1][1]?.headers).toMatchObject(renewed)
    expect(callsTo(ROUTE)).toHaveLength(1)
  })

  it('reprend aussi quand la connexion est morte sans le dire', async () => {
    const { callsTo } = openOrder({ [STREAM]: [trackingStream().response, trackingStream().response] })
    await vi.waitFor(() => expect(callsTo(STREAM)).toHaveLength(1))

    await pass(SILENCE_LIMIT_MS + RECONNECT_DELAY_MS)

    await vi.waitFor(() => expect(callsTo(STREAM)).toHaveLength(2))
  })

  it('suit quand même le livreur si le flux ne s’ouvre pas, en relisant l’état', async () => {
    const { callsTo } = openOrder({
      [TRACKING]: () => Response.json(onTheWay()),
      [STREAM]: new Response(null, { status: 503 }),
    })

    expect(await screen.findByText('En direct')).toBeInTheDocument()
    await pass(2 * RECONNECT_DELAY_MS)
    expect(callsTo(TRACKING).length).toBeGreaterThanOrEqual(3)
  })

  it('montre le badge seul tant que le trajet manque, puis la carte', async () => {
    openOrder({
      [TRACKING]: () => Response.json(onTheWay()),
      [ROUTE]: [new Response(null, { status: 503 }), Response.json(route)],
      [STREAM]: trackingStream().response,
    })

    expect(await screen.findByText('En direct')).toBeInTheDocument()
    expect(screen.queryByRole('img', MAP)).not.toBeInTheDocument()
    await pass(RECONNECT_DELAY_MS)
    expect(await screen.findByRole('img', MAP)).toBeInTheDocument()
  })

  it('retire la carte dès que Delivery dit la commande livrée, sans attendre Order', async () => {
    const stream = trackingStream()
    const { callsTo } = openOrder({ [STREAM]: stream.response })
    await act(async () => stream.send(onTheWay()))
    await screen.findByRole('img', MAP)

    await act(async () => {
      stream.send({ ...onTheWay(), status: 'DELIVERED' })
      stream.close()
    })

    expect(await screen.findByText(/Bon appétit/)).toBeInTheDocument()
    expect(screen.queryByRole('img', MAP)).not.toBeInTheDocument()
    expect(screen.queryByText('En direct')).not.toBeInTheDocument()
    await pass(2 * RECONNECT_DELAY_MS)
    expect(callsTo(TRACKING)).toHaveLength(1)
  })

  it('retire la carte quand Order dit la commande livrée, même si le suivi est coupé', async () => {
    openOrder({
      '/orders/o1': [order('IN_DELIVERY'), order('DELIVERED')],
      [TRACKING]: () => Response.json(onTheWay()),
      [STREAM]: trackingStream().response,
    })
    await screen.findByRole('img', MAP)

    await pass(RECONNECT_DELAY_MS)

    expect(await screen.findByText(/Bon appétit/)).toBeInTheDocument()
    expect(screen.queryByRole('img', MAP)).not.toBeInTheDocument()
  })

  it('reprend après un jeton expiré', async () => {
    const { callsTo } = openOrder({
      [TRACKING]: [new Response(null, { status: 401 }), () => Response.json(onTheWay())],
      [STREAM]: trackingStream().response,
    })
    await vi.waitFor(() => expect(callsTo(TRACKING)).toHaveLength(1))

    await pass(RECONNECT_DELAY_MS)

    expect(await screen.findByText('En direct')).toBeInTheDocument()
  })

  it('cesse de demander un suivi qui lui est refusé', async () => {
    const { callsTo } = openOrder({ [TRACKING]: new Response(null, { status: 403 }) })
    await screen.findByText('Un livreur apporte votre commande.')

    await pass(2 * RECONNECT_DELAY_MS)

    expect(callsTo(TRACKING)).toHaveLength(1)
  })

  it('oublie la livraison en passant à une autre commande', async () => {
    const stream = trackingStream()
    openOrder({ [STREAM]: stream.response, '/orders/o2': order('PAID', 'o2') })
    await act(async () => stream.send(tracking('DELIVERED')))
    await screen.findByText(/Bon appétit/)

    fireEvent.click(screen.getByRole('link', { name: 'Autre commande' }))

    await vi.waitFor(() => expect(screen.getByRole('status')).toHaveTextContent('Paiement accepté'))
    expect(screen.queryByText(/Bon appétit/)).not.toBeInTheDocument()
  })

  it('ferme la connexion quand on quitte la page, et ne la rouvre pas', async () => {
    const { callsTo, unmount } = openOrder({ [STREAM]: trackingStream().response })
    await vi.waitFor(() => expect(callsTo(STREAM)).toHaveLength(1))
    const connection = callsTo(STREAM)[0][1]?.signal
    expect(connection?.aborted).toBe(false)

    unmount()

    expect(connection?.aborted).toBe(true)
    await pass(SILENCE_LIMIT_MS + 2 * RECONNECT_DELAY_MS)
    expect(callsTo(TRACKING)).toHaveLength(1)
  })
})
