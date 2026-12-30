import { act, screen } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { REFRESH_INTERVAL_MS } from '../orders/useOrderTracking'
import { deliveryRoutes, tracking } from '../test/delivery'
import { renderPage, stubGateway } from '../test/render'
import { OrderPage } from './OrderPage'

const ORDER = '/orders/o1'

function order(status: string) {
  return Response.json({
    id: 'o1',
    restaurantName: 'Bella Pasta',
    createdAt: '2026-12-24T12:00:00Z',
    status,
    totalAmount: 29,
    items: [{ menuItemId: 'm1', productName: 'Spaghetti Bolognese', quantity: 2, unitPrice: 12, lineTotal: 24 }],
    deliveryAddress: { street: '8 place du Théâtre', postalCode: '59800', city: 'Lille', country: 'FR' },
  })
}

function renderOrder() {
  renderPage(<OrderPage />, { at: '/commandes/o1', path: '/commandes/:orderId' })
}

/** Laisse passer le délai entre deux lectures de la commande. */
async function nextRefresh() {
  await act(() => vi.advanceTimersByTimeAsync(REFRESH_INTERVAL_MS))
}

beforeEach(() => {
  // Le temps réel avance aussi : Testing Library attend encore ses éléments normalement.
  vi.useFakeTimers({ shouldAdvanceTime: true })
})

afterEach(() => {
  vi.useRealTimers()
  vi.unstubAllGlobals()
})

describe('OrderPage', () => {
  it('suit la commande étape par étape, puis cesse de la relire une fois livrée', async () => {
    const gateway = stubGateway({
      [ORDER]: [order('PAID'), order('IN_DELIVERY'), order('DELIVERED')],
      ...deliveryRoutes(tracking('PICKED_UP')),
    })
    const orderReadings = () => gateway.mock.calls.filter(([url]) => url.endsWith(ORDER))
    renderOrder()

    // Le chargement porte lui aussi le rôle status : attendre d'abord la commande.
    expect(await screen.findByRole('heading', { name: 'Commande chez Bella Pasta' })).toBeInTheDocument()
    expect(screen.getByRole('status')).toHaveTextContent('Paiement accepté')
    expect(screen.getByText('Paiement accepté', { selector: 'li' })).toHaveAttribute('aria-current', 'step')
    expect(screen.getByText(/8 place du Théâtre, 59800 Lille, FR/)).toBeInTheDocument()

    await nextRefresh()
    expect(screen.getByRole('status')).toHaveTextContent('En route vers vous')
    expect(screen.getByText('Un livreur apporte votre commande.')).toBeInTheDocument()

    await nextRefresh()
    expect(screen.getByRole('status')).toHaveTextContent('Livrée')
    expect(screen.getByText(/Bon appétit/)).toBeInTheDocument()

    await nextRefresh()
    expect(orderReadings()).toHaveLength(3)
  })

  it("dit qu'une commande annulée l'est, sans les étapes", async () => {
    stubGateway({ [ORDER]: order('CANCELLED') })
    renderOrder()

    expect(await screen.findByText(/Votre commande a été annulée/)).toBeInTheDocument()
    expect(screen.queryByRole('list', { name: 'Avancement de la commande' })).not.toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Commander à nouveau' })).toHaveAttribute('href', '/')
  })

  it('garde le dernier statut quand une lecture échoue, et réessaie', async () => {
    stubGateway({
      [ORDER]: [order('DELIVERY_PENDING'), new Response(null, { status: 503 }), order('IN_DELIVERY')],
      ...deliveryRoutes(tracking('AVAILABLE')),
    })
    renderOrder()
    expect(await screen.findByText('Votre commande attend un livreur.')).toBeInTheDocument()

    await nextRefresh()
    expect(screen.getByText(/La mise à jour du statut a échoué/)).toBeInTheDocument()
    expect(screen.getByRole('status')).toHaveTextContent('En attente du livreur')

    await nextRefresh()
    expect(screen.getByRole('status')).toHaveTextContent('En route vers vous')
    expect(screen.queryByText(/La mise à jour du statut a échoué/)).not.toBeInTheDocument()
  })

  it("arrête le suivi d'une commande introuvable", async () => {
    const gateway = stubGateway({
      [ORDER]: Response.json({ title: 'Not Found', detail: 'Commande inconnue.' }, { status: 404 }),
    })
    renderOrder()

    expect(await screen.findByRole('alert')).toHaveTextContent('Commande inconnue.')
    await nextRefresh()
    expect(gateway).toHaveBeenCalledTimes(1)
  })
})
