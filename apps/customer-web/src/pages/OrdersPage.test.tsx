import { screen } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { renderPage, stubGateway } from '../test/render'
import { OrdersPage } from './OrdersPage'

const ORDERS_OF_CUSTOMER = '/customers/client-1/orders'

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('OrdersPage', () => {
  it('liste les commandes de la personne, chacune vers son suivi', async () => {
    stubGateway({
      [ORDERS_OF_CUSTOMER]: Response.json([
        { id: 'o1', restaurantName: 'Bella Pasta', createdAt: '2026-12-24T12:00:00Z', totalAmount: 29, status: 'IN_DELIVERY' },
      ]),
    })
    renderPage(<OrdersPage />, { at: '/commandes', path: '/commandes' })

    const link = await screen.findByRole('link', { name: /Bella Pasta, le/ })
    expect(link).toHaveAttribute('href', '/commandes/o1')
    expect(screen.getByText('En route vers vous')).toBeInTheDocument()
    expect(screen.getByText(/29,00/)).toBeInTheDocument()
  })

  it("dit quand la personne n'a encore rien commandé", async () => {
    stubGateway({ [ORDERS_OF_CUSTOMER]: Response.json([]) })
    renderPage(<OrdersPage />, { at: '/commandes', path: '/commandes' })

    expect(await screen.findByText(/Aucune commande pour l'instant/)).toBeInTheDocument()
  })

  it('propose de se reconnecter quand la session a expiré', async () => {
    stubGateway({ [ORDERS_OF_CUSTOMER]: new Response(null, { status: 401 }) })
    renderPage(<OrdersPage />, { at: '/commandes', path: '/commandes' })

    expect(await screen.findByRole('alert')).toHaveTextContent('Votre session a expiré')
    expect(screen.getByRole('button', { name: 'Se reconnecter' })).toBeInTheDocument()
  })
})
