import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes } from 'react-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { Cart } from '../cart/cart'
import { CART_STORAGE_KEY, renderPage, signedIn } from '../test/render'
import { Layout } from './Layout'

const cart: Cart = {
  orderKey: 'cle-du-panier',
  restaurantId: 'r1',
  restaurantName: 'Bella Pasta',
  lines: [
    { menuItemId: 'm1', name: 'Spaghetti Bolognese', unitPrice: 12, quantity: 2 },
    { menuItemId: 'm2', name: 'Garlic Bread', unitPrice: 5, quantity: 1 },
  ],
}

function LayoutWithPage() {
  return (
    <Routes>
      <Route element={<Layout />}>
        <Route index element={<p>Contenu de la page</p>} />
      </Route>
    </Routes>
  )
}

afterEach(() => {
  localStorage.clear()
})

describe('Layout', () => {
  it('montre la navigation, le nombre d’articles du panier et la personne connectée', () => {
    renderPage(<LayoutWithPage />, { at: '/', path: '/*', cart })

    const navigation = screen.getByRole('navigation', { name: 'Navigation principale' })
    expect(navigation).toHaveTextContent('Mes commandes')
    expect(screen.getByLabelText('3 articles')).toHaveTextContent('3')
    expect(screen.getByText('demo-client')).toBeInTheDocument()
    expect(screen.getByText('Contenu de la page')).toBeInTheDocument()
  })

  it("n'affiche ni navigation ni compte à une personne non connectée", () => {
    renderPage(<LayoutWithPage />, { at: '/', path: '/*', auth: signedIn({ customer: null }) })

    expect(screen.queryByRole('navigation')).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Se déconnecter' })).not.toBeInTheDocument()
  })

  it('vide le panier en déconnectant la personne', async () => {
    const logout = vi.fn().mockResolvedValue(undefined)
    renderPage(<LayoutWithPage />, { at: '/', path: '/*', cart, auth: signedIn({ logout }) })

    await userEvent.click(screen.getByRole('button', { name: 'Se déconnecter' }))

    expect(logout).toHaveBeenCalled()
    expect(localStorage.getItem(CART_STORAGE_KEY)).toBeNull()
    expect(screen.getByLabelText('0 article')).toHaveTextContent('0')
  })
})
