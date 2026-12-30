import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes } from 'react-router'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { AuthContext, type AuthContextValue } from '../auth/authContext'
import type { Cart } from '../cart/cart'
import { CartProvider } from '../cart/CartProvider'
import { CheckoutPage } from './CheckoutPage'

const cart: Cart = {
  restaurantId: 'r1',
  restaurantName: 'Bella Pasta',
  lines: [
    { menuItemId: 'm1', name: 'Spaghetti Bolognese', unitPrice: 12, quantity: 2 },
    { menuItemId: 'm2', name: 'Garlic Bread', unitPrice: 5, quantity: 1 },
  ],
}

const auth: AuthContextValue = {
  customer: { id: 'client-1', displayName: 'demo-client', accessToken: 'jeton' },
  ready: true,
  login: vi.fn(),
  logout: vi.fn(),
}

function renderCheckout() {
  render(
    <AuthContext.Provider value={auth}>
      <CartProvider>
        <MemoryRouter initialEntries={['/commande']}>
          <Routes>
            <Route path="/commande" element={<CheckoutPage />} />
            <Route path="/commandes/:orderId" element={<p>Suivi de la commande</p>} />
          </Routes>
        </MemoryRouter>
      </CartProvider>
    </AuthContext.Provider>,
  )
}

async function fillAddress() {
  const user = userEvent.setup()
  await user.type(screen.getByLabelText('Rue et numéro'), '8 place du Théâtre')
  await user.type(screen.getByLabelText('Code postal'), '59800')
  await user.type(screen.getByLabelText('Ville'), 'Lille')
  return user
}

beforeEach(() => {
  localStorage.setItem('goodfood.cart', JSON.stringify(cart))
})

afterEach(() => {
  localStorage.clear()
  vi.unstubAllGlobals()
})

describe('CheckoutPage', () => {
  it('crée la commande avec le total attendu, puis ouvre son suivi et vide le panier', async () => {
    const fetchMock = vi.fn().mockResolvedValue(Response.json({ id: 'commande-1' }, { status: 201 }))
    vi.stubGlobal('fetch', fetchMock)
    renderCheckout()

    const user = await fillAddress()
    await user.click(screen.getByRole('button', { name: /Commander pour 29,00/ }))

    expect(await screen.findByText('Suivi de la commande')).toBeInTheDocument()
    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe('http://gateway.test/orders')
    expect(init.headers['Idempotency-Key']).toMatch(/^[0-9a-f-]{36}$/)
    expect(JSON.parse(init.body)).toEqual({
      restaurantId: 'r1',
      items: [
        { menuItemId: 'm1', quantity: 2 },
        { menuItemId: 'm2', quantity: 1 },
      ],
      expectedTotal: 29,
      deliveryAddress: { street: '8 place du Théâtre', postalCode: '59800', city: 'Lille', country: 'FR', instructions: null },
    })
    expect(localStorage.getItem('goodfood.cart')).toBeNull()
  })

  it("montre le refus d'Order, garde le panier et renvoie la même clé au nouvel essai", async () => {
    const fetchMock = vi
      .fn()
      .mockResolvedValueOnce(
        Response.json({ title: 'Catalogue indisponible', detail: 'Les prix ne peuvent pas être vérifiés pour l’instant.' }, { status: 503 }),
      )
      .mockResolvedValueOnce(Response.json({ id: 'commande-1' }, { status: 201 }))
    vi.stubGlobal('fetch', fetchMock)
    renderCheckout()

    const user = await fillAddress()
    const submit = screen.getByRole('button', { name: /Commander/ })
    await user.click(submit)

    expect(await screen.findByRole('alert')).toHaveTextContent('Les prix ne peuvent pas être vérifiés')
    expect(localStorage.getItem('goodfood.cart')).not.toBeNull()

    await user.click(submit)
    expect(await screen.findByText('Suivi de la commande')).toBeInTheDocument()
    const firstKey = fetchMock.mock.calls[0][1].headers['Idempotency-Key']
    const secondKey = fetchMock.mock.calls[1][1].headers['Idempotency-Key']
    expect(secondKey).toBe(firstKey)
  })
})
