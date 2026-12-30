import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes } from 'react-router'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { AuthContext, type AuthContextValue } from '../auth/authContext'
import type { Cart } from '../cart/cart'
import { CartProvider } from '../cart/CartProvider'
import { CART_STORAGE_KEY } from '../test/render'
import { CheckoutPage } from './CheckoutPage'

const cart: Cart = {
  orderKey: 'cle-du-panier',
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
  return render(
    <AuthContext.Provider value={auth}>
      <CartProvider>
        <MemoryRouter initialEntries={['/commande']}>
          <Routes>
            <Route path="/commande" element={<CheckoutPage />} />
            <Route path="/commandes/:orderId" element={<p>Suivi de la commande</p>} />
            <Route path="/panier" element={<p>Le panier</p>} />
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

/** La page change d'abord, puis le panier se vide, un instant après. */
const expectEmptiedCart = () => waitFor(() => expect(localStorage.getItem(CART_STORAGE_KEY)).toBeNull())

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
    expect(init.headers['Idempotency-Key']).toBe(cart.orderKey)
    expect(JSON.parse(init.body)).toEqual({
      restaurantId: 'r1',
      items: [
        { menuItemId: 'm1', quantity: 2 },
        { menuItemId: 'm2', quantity: 1 },
      ],
      expectedTotal: 29,
      deliveryAddress: { street: '8 place du Théâtre', postalCode: '59800', city: 'Lille', country: 'FR', instructions: null },
    })
    await expectEmptiedCart()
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

  it("bloque le bouton pendant l'envoi : un double clic n'envoie qu'une commande", async () => {
    const fetchMock = vi.fn(() => new Promise<Response>(() => {}))
    vi.stubGlobal('fetch', fetchMock)
    renderCheckout()

    const user = await fillAddress()
    await user.dblClick(screen.getByRole('button', { name: /Commander/ }))

    expect(screen.getByRole('button', { name: 'Envoi de la commande…' })).toBeDisabled()
    expect(fetchMock).toHaveBeenCalledTimes(1)
  })

  it('renvoie au panier quand il est vide', () => {
    localStorage.clear()
    renderCheckout()

    expect(screen.getByText('Le panier')).toBeInTheDocument()
  })

  it('garde le panier et propose de se reconnecter quand le jeton a expiré', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(Response.json({ title: 'Jeton refusé' }, { status: 401 })))
    renderCheckout()

    const user = await fillAddress()
    await user.click(screen.getByRole('button', { name: /Commander/ }))
    await user.click(await screen.findByRole('button', { name: 'Se reconnecter' }))

    expect(auth.login).toHaveBeenCalledWith('/commande')
    expect(localStorage.getItem(CART_STORAGE_KEY)).not.toBeNull()
  })

  it('renvoie la même clé depuis une page rechargée, quand la première réponse a été perdue', async () => {
    const fetchMock = vi
      .fn()
      .mockRejectedValueOnce(new TypeError('Failed to fetch'))
      .mockResolvedValueOnce(Response.json({ id: 'commande-1' }, { status: 200 }))
    vi.stubGlobal('fetch', fetchMock)
    const page = renderCheckout()
    await (await fillAddress()).click(screen.getByRole('button', { name: /Commander/ }))
    expect(await screen.findByRole('alert')).toHaveTextContent('Le serveur ne répond pas')

    page.unmount()
    renderCheckout()
    await (await fillAddress()).click(screen.getByRole('button', { name: /Commander/ }))

    expect(await screen.findByText('Suivi de la commande')).toBeInTheDocument()
    const keys = fetchMock.mock.calls.map(([, init]) => init.headers['Idempotency-Key'])
    expect(keys).toEqual([cart.orderKey, cart.orderKey])
  })

  it('garde le panier et sa clé quand la cliente quitte la page avant la réponse', async () => {
    let answer: (response: Response) => void = () => {}
    vi.stubGlobal('fetch', vi.fn(() => new Promise<Response>((resolve) => { answer = resolve })))
    renderCheckout()
    const user = await fillAddress()
    await user.click(screen.getByRole('button', { name: /Commander/ }))

    await user.click(screen.getByRole('link', { name: 'Modifier le panier' }))
    await act(async () => answer(Response.json({ id: 'commande-1' }, { status: 201 })))

    expect(screen.getByText('Le panier')).toBeInTheDocument()
    expect(localStorage.getItem(CART_STORAGE_KEY)).toContain(cart.orderKey)
  })

  it('mène à la commande existante quand Order dit que la clé a déjà servi, et vide le panier', async () => {
    const conflict = { title: "Clé d'idempotence déjà utilisée", detail: 'Déjà servi.', orderId: 'commande-1' }
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(Response.json(conflict, { status: 409 })))
    renderCheckout()

    await (await fillAddress()).click(screen.getByRole('button', { name: /Commander/ }))

    expect(await screen.findByRole('heading', { name: 'Votre commande était déjà enregistrée' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Suivre la commande' })).toHaveAttribute('href', '/commandes/commande-1')
    await expectEmptiedCart()
  })
})
