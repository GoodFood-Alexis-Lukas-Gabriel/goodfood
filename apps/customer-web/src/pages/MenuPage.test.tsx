import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { Cart } from '../cart/cart'
import { CART_STORAGE_KEY, renderPage, stubGateway } from '../test/render'
import { MenuPage } from './MenuPage'

const restaurant = { id: 'r1', name: 'Bella Pasta', address: '8 place du Théâtre', city: 'Lille' }
const menu = [
  { id: 'm1', name: 'Spaghetti Bolognese', description: 'Sauce maison', price: 12, category: 'Pâtes', isAvailable: true },
  { id: 'm2', name: 'Lasagnes', description: null, price: 13.5, category: 'Pâtes', isAvailable: false },
  { id: 'm3', name: 'Tiramisu', description: null, price: 6, category: 'Desserts', isAvailable: true },
]

const cartElsewhere: Cart = {
  orderKey: 'cle-du-panier',
  restaurantId: 'r2',
  restaurantName: 'Sushi Bar',
  lines: [{ menuItemId: 's1', name: 'Maki', unitPrice: 8, quantity: 1 }],
}

function savedCart(): Cart {
  return JSON.parse(localStorage.getItem(CART_STORAGE_KEY) ?? 'null') as Cart
}

function renderMenu(cart?: Cart) {
  stubGateway({
    '/catalog/restaurants/r1': Response.json(restaurant),
    '/catalog/restaurants/r1/menu': Response.json(menu),
  })
  renderPage(<MenuPage />, { at: '/restaurants/r1', path: '/restaurants/:restaurantId', cart })
}

afterEach(() => {
  localStorage.clear()
  vi.unstubAllGlobals()
  vi.restoreAllMocks()
})

describe('MenuPage', () => {
  it('range les plats par catégorie et montre ceux qui sont indisponibles', async () => {
    renderMenu()

    expect(await screen.findByRole('heading', { name: 'Bella Pasta' })).toBeInTheDocument()
    const pasta = screen.getByRole('region', { name: 'Pâtes' })
    expect(within(pasta).getByText('Sauce maison')).toBeInTheDocument()
    expect(within(pasta).getByText('Indisponible')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Ajouter Lasagnes au panier' })).not.toBeInTheDocument()
    expect(screen.getByRole('region', { name: 'Desserts' })).toHaveTextContent('Tiramisu')
  })

  it("ajoute un plat au panier et l'annonce", async () => {
    renderMenu()

    await userEvent.click(await screen.findByRole('button', { name: 'Ajouter Spaghetti Bolognese au panier' }))

    expect(screen.getByRole('status')).toHaveTextContent('Spaghetti Bolognese ajouté au panier.')
    expect(savedCart()).toEqual({
      orderKey: expect.any(String),
      restaurantId: 'r1',
      restaurantName: 'Bella Pasta',
      lines: [{ menuItemId: 'm1', name: 'Spaghetti Bolognese', unitPrice: 12, quantity: 1 }],
    })
  })

  it("garde le panier d'un autre restaurant si la personne refuse de le vider", async () => {
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false)
    renderMenu(cartElsewhere)

    await userEvent.click(await screen.findByRole('button', { name: 'Ajouter Tiramisu au panier' }))

    expect(confirm).toHaveBeenCalledWith(expect.stringContaining('Sushi Bar'))
    expect(savedCart()).toEqual(cartElsewhere)
  })

  it("remplace le panier d'un autre restaurant si la personne accepte", async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true)
    renderMenu(cartElsewhere)

    await userEvent.click(await screen.findByRole('button', { name: 'Ajouter Tiramisu au panier' }))

    expect(savedCart().restaurantId).toBe('r1')
    expect(savedCart().lines).toHaveLength(1)
  })

  it('dit quand un restaurant n’a pas encore de carte', async () => {
    stubGateway({
      '/catalog/restaurants/r1': Response.json(restaurant),
      '/catalog/restaurants/r1/menu': Response.json([]),
    })
    renderPage(<MenuPage />, { at: '/restaurants/r1', path: '/restaurants/:restaurantId' })

    expect(await screen.findByText("Ce restaurant n'a pas encore de carte.")).toBeInTheDocument()
  })

  it('montre une erreur quand le restaurant est introuvable', async () => {
    stubGateway({
      '/catalog/restaurants/r1': Response.json({ title: 'Not Found', detail: 'Restaurant inconnu.' }, { status: 404 }),
      '/catalog/restaurants/r1/menu': Response.json([]),
    })
    renderPage(<MenuPage />, { at: '/restaurants/r1', path: '/restaurants/:restaurantId' })

    expect(await screen.findByRole('alert')).toHaveTextContent('Restaurant inconnu.')
  })
})
