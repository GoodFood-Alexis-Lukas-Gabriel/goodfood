import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import axe from 'axe-core'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { App } from './App'
import type { Cart } from './cart/cart'
import { deliveryRoutes, route, tracking } from './test/delivery'
import { renderPage, signedIn, stubGateway } from './test/render'

const restaurant = { id: 'r1', name: 'Bella Pasta', address: '8 place du Théâtre', city: 'Lille' }
const menu = [{ id: 'm1', name: 'Bolognese', description: null, price: 12, category: 'Pâtes', isAvailable: true }]
const order = (status: string) => ({
  id: 'o1',
  restaurantName: 'Bella Pasta',
  createdAt: '2026-12-24T12:00:00Z',
  status,
  totalAmount: 12,
  items: [{ menuItemId: 'm1', productName: 'Bolognese', quantity: 1, unitPrice: 12, lineTotal: 12 }],
  deliveryAddress: { street: '8 place du Théâtre', postalCode: '59800', city: 'Lille', country: 'FR' },
})

async function expectAccessiblePage(title: string) {
  await screen.findByRole('heading', { name: title, level: 1 })
  // Contrôle du contraste coupé : jsdom ne dessine rien, seul un vrai navigateur peut le mesurer.
  const { violations } = await axe.run(document.body, { rules: { 'color-contrast': { enabled: false } } })
  expect(violations.map((violation) => violation.id)).toEqual([])
}

type User = ReturnType<typeof userEvent.setup>

async function placeOrder(user: User) {
  await user.type(screen.getByLabelText('Rue et numéro'), '8 place du Théâtre')
  await user.type(screen.getByLabelText('Code postal'), '59800')
  await user.type(screen.getByLabelText('Ville'), 'Lille')
  await user.click(screen.getByRole('button', { name: /Commander/ }))
}

afterEach(() => {
  localStorage.clear()
  vi.unstubAllGlobals()
})

describe('App', () => {
  it('mène des restaurants à la commande livrée, sur des pages accessibles', async () => {
    const user = userEvent.setup()
    stubGateway({
      '/catalog/restaurants': Response.json([restaurant]),
      '/catalog/restaurants/r1': Response.json(restaurant),
      '/catalog/restaurants/r1/menu': Response.json(menu),
      '/orders': Response.json(order('PENDING_PAYMENT'), { status: 201 }),
      '/orders/o1': Response.json(order('DELIVERED')),
      '/customers/client-1/orders': Response.json([order('DELIVERED')]),
    })
    renderPage(<App />, { at: '/', path: '/*' })

    await expectAccessiblePage('Restaurants')
    await user.click(await screen.findByRole('link', { name: 'Bella Pasta' }))
    await expectAccessiblePage('Bella Pasta')
    await user.click(screen.getByRole('button', { name: 'Ajouter Bolognese au panier' }))
    await user.click(screen.getByRole('link', { name: 'Voir le panier' }))
    await expectAccessiblePage('Panier')
    await user.click(screen.getByRole('link', { name: 'Valider le panier' }))
    await expectAccessiblePage('Adresse de livraison')
    await placeOrder(user)
    await expectAccessiblePage('Commande chez Bella Pasta')
    expect(screen.getByText('Votre commande a été livrée. Bon appétit !')).toBeInTheDocument()

    await user.click(screen.getByRole('link', { name: 'Mes commandes' }))
    await expectAccessiblePage('Mes commandes')
    expect(await screen.findByText('Livrée')).toBeInTheDocument()
  })

  it('dit sur une page accessible que la commande était déjà enregistrée', async () => {
    const cart: Cart = {
      orderKey: 'cle-du-panier',
      restaurantId: 'r1',
      restaurantName: 'Bella Pasta',
      lines: [{ menuItemId: 'm1', name: 'Bolognese', unitPrice: 12, quantity: 1 }],
    }
    stubGateway({ '/orders': Response.json({ title: 'Clé déjà utilisée', orderId: 'o1' }, { status: 409 }) })
    renderPage(<App />, { at: '/commande', path: '/*', cart })

    await placeOrder(userEvent.setup())

    await expectAccessiblePage('Votre commande était déjà enregistrée')
  })

  it('montre le livreur sur une page accessible', async () => {
    const position = { ...route.start, recordedAt: new Date().toISOString() }
    stubGateway({
      '/orders/o1': Response.json(order('IN_DELIVERY')),
      ...deliveryRoutes(tracking('IN_TRANSIT', position)),
    })
    renderPage(<App />, { at: '/commandes/o1', path: '/*' })

    expect(await screen.findByRole('img', { name: /^Carte/ })).toBeInTheDocument()
    await expectAccessiblePage('Commande chez Bella Pasta')
  })

  it('montre une commande annulée sur une page accessible', async () => {
    stubGateway({ '/orders/o1': Response.json(order('CANCELLED')) })
    renderPage(<App />, { at: '/commandes/o1', path: '/*' })

    await expectAccessiblePage('Commande chez Bella Pasta')
    expect(screen.getByRole('status')).toHaveTextContent('Annulée')
  })

  it('ouvre la liste des restaurants à l’accueil', async () => {
    stubGateway({ '/catalog/restaurants': Response.json([]) })
    renderPage(<App />, { at: '/', path: '/*' })

    expect(await screen.findByRole('heading', { name: 'Restaurants' })).toBeInTheDocument()
  })

  it('répond à une adresse inconnue par une page introuvable', () => {
    renderPage(<App />, { at: '/nulle-part', path: '/*' })

    expect(screen.getByRole('heading', { name: 'Page introuvable' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Retour aux restaurants' })).toHaveAttribute('href', '/')
  })

  it('montre la page de connexion, accessible, sans exiger de connexion', async () => {
    renderPage(<App />, { at: '/connexion', path: '/*', auth: signedIn({ customer: null }) })

    await expectAccessiblePage('Connexion')
  })
})
