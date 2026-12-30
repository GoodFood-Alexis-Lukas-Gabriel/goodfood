import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it } from 'vitest'
import type { Cart } from '../cart/cart'
import { renderPage } from '../test/render'
import { CartPage } from './CartPage'

const cart: Cart = {
  orderKey: 'cle-du-panier',
  restaurantId: 'r1',
  restaurantName: 'Bella Pasta',
  lines: [
    { menuItemId: 'm1', name: 'Spaghetti Bolognese', unitPrice: 12, quantity: 2 },
    { menuItemId: 'm2', name: 'Garlic Bread', unitPrice: 5, quantity: 1 },
  ],
}

function total() {
  return screen.getByRole('complementary', { name: 'Total du panier' })
}

afterEach(() => {
  localStorage.clear()
})

describe('CartPage', () => {
  it('dit que le panier est vide, avec un lien vers les restaurants', () => {
    renderPage(<CartPage />, { at: '/panier', path: '/panier' })

    expect(screen.getByText('Votre panier est vide.')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Choisir un restaurant' })).toHaveAttribute('href', '/')
  })

  it('montre les lignes, le total et le lien vers la commande', () => {
    renderPage(<CartPage />, { at: '/panier', path: '/panier', cart })

    expect(screen.getByRole('link', { name: 'Bella Pasta' })).toHaveAttribute('href', '/restaurants/r1')
    expect(total()).toHaveTextContent(/29,00/)
    expect(screen.getByRole('link', { name: 'Valider le panier' })).toHaveAttribute('href', '/commande')
  })

  it('change les quantités et recalcule le total', async () => {
    renderPage(<CartPage />, { at: '/panier', path: '/panier', cart })
    const user = userEvent.setup()

    await user.click(screen.getByRole('button', { name: 'Ajouter un Garlic Bread' }))
    expect(total()).toHaveTextContent(/34,00/)

    await user.click(screen.getByRole('button', { name: 'Retirer un Spaghetti Bolognese' }))
    expect(total()).toHaveTextContent(/22,00/)
  })

  it('supprime une ligne, puis vide le panier avec la dernière', async () => {
    renderPage(<CartPage />, { at: '/panier', path: '/panier', cart })
    const user = userEvent.setup()

    await user.click(screen.getByRole('button', { name: 'Supprimer Garlic Bread' }))
    expect(screen.queryByText('Garlic Bread')).not.toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Supprimer Spaghetti Bolognese' }))
    expect(screen.getByText('Votre panier est vide.')).toBeInTheDocument()
  })
})
