import { render, screen } from '@testing-library/react'
import { MemoryRouter, Route, Routes, useSearchParams } from 'react-router'
import { describe, expect, it, vi } from 'vitest'
import { AuthContext, type AuthContextValue, type Customer } from './authContext'
import { RequireAuth } from './RequireAuth'

const customer: Customer = { id: 'client-1', displayName: 'demo-client', accessToken: 'jeton' }

function LoginProbe() {
  const [searchParams] = useSearchParams()
  return <p>Connexion, retour vers {searchParams.get('retour')}</p>
}

function renderProtectedPage(auth: Partial<AuthContextValue>) {
  const value: AuthContextValue = { customer: null, ready: true, login: vi.fn(), logout: vi.fn(), ...auth }
  render(
    <AuthContext.Provider value={value}>
      <MemoryRouter initialEntries={['/commandes/42']}>
        <Routes>
          <Route path="/connexion" element={<LoginProbe />} />
          <Route element={<RequireAuth />}>
            <Route path="/commandes/:orderId" element={<p>Suivi de la commande</p>} />
          </Route>
        </Routes>
      </MemoryRouter>
    </AuthContext.Provider>,
  )
}

describe('RequireAuth', () => {
  it('envoie une personne non connectée vers la connexion, en gardant la page demandée', () => {
    renderProtectedPage({ customer: null })

    expect(screen.getByText('Connexion, retour vers /commandes/42')).toBeInTheDocument()
    expect(screen.queryByText('Suivi de la commande')).not.toBeInTheDocument()
  })

  it('affiche la page à une personne connectée', () => {
    renderProtectedPage({ customer })

    expect(screen.getByText('Suivi de la commande')).toBeInTheDocument()
  })

  it("attend de savoir si quelqu'un est connecté avant de décider", () => {
    renderProtectedPage({ ready: false })

    expect(screen.getByRole('status')).toHaveTextContent('Vérification de la connexion')
    expect(screen.queryByText(/Connexion, retour/)).not.toBeInTheDocument()
  })
})
