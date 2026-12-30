import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes } from 'react-router'
import { describe, expect, it, vi } from 'vitest'
import { AuthContext, type AuthContextValue } from '../auth/authContext'
import type { LoginPageState } from '../auth/returnTo'
import { CurrentLocation } from '../test/CurrentLocation'
import { signedIn } from '../test/render'
import { LoginPage } from './LoginPage'

function renderLogin(auth: AuthContextValue, search = '', state?: LoginPageState) {
  render(
    <AuthContext.Provider value={auth}>
      <MemoryRouter initialEntries={[{ pathname: '/connexion', search, state }]}>
        <Routes>
          <Route path="/connexion" element={<LoginPage />} />
          <Route path="*" element={<CurrentLocation />} />
        </Routes>
      </MemoryRouter>
    </AuthContext.Provider>,
  )
}

describe('LoginPage', () => {
  it("attend de savoir si quelqu'un est connecté", () => {
    renderLogin(signedIn({ customer: null, ready: false }))

    expect(screen.getByRole('status')).toHaveTextContent('Vérification de la connexion')
  })

  it('envoie vers Keycloak avec la page où revenir', async () => {
    const login = vi.fn(() => new Promise<void>(() => {}))
    renderLogin(signedIn({ customer: null, login }), '?retour=%2Fcommandes%2F42')

    await userEvent.click(screen.getByRole('button', { name: 'Se connecter' }))

    expect(login).toHaveBeenCalledWith('/commandes/42')
    expect(screen.getByRole('button', { name: 'Redirection…' })).toBeDisabled()
  })

  it('refuse une page de retour hors du site', async () => {
    const login = vi.fn().mockResolvedValue(undefined)
    renderLogin(signedIn({ customer: null, login }), '?retour=%2F%2Fexemple.com')

    await userEvent.click(screen.getByRole('button', { name: 'Se connecter' }))

    expect(login).toHaveBeenCalledWith('/')
  })

  it("montre l'échec de la connexion précédente", () => {
    renderLogin(signedIn({ customer: null }), '', { failure: 'La connexion a échoué. Réessayez.' })

    expect(screen.getByRole('alert')).toHaveTextContent('La connexion a échoué')
  })

  it('le dit quand Keycloak ne répond pas, et laisse réessayer', async () => {
    const login = vi
      .fn(() => new Promise<void>(() => {}))
      .mockRejectedValueOnce(new TypeError('Failed to fetch'))
    renderLogin(signedIn({ customer: null, login }))

    await userEvent.click(screen.getByRole('button', { name: 'Se connecter' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Le service de connexion ne répond pas')

    await userEvent.click(screen.getByRole('button', { name: 'Se connecter' }))

    expect(login).toHaveBeenCalledTimes(2)
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('rend le bouton à la personne qui revient de Keycloak par « Précédent »', async () => {
    // oidc-client-ts finit sa redirection sans erreur quand le navigateur montre de nouveau la page.
    const login = vi.fn().mockResolvedValue(undefined)
    renderLogin(signedIn({ customer: null, login }))

    await userEvent.click(screen.getByRole('button', { name: 'Se connecter' }))

    expect(screen.getByRole('button', { name: 'Se connecter' })).toBeEnabled()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('renvoie une personne déjà connectée vers la page demandée', () => {
    renderLogin(signedIn(), '?retour=%2Fpanier')

    expect(screen.getByTestId('location')).toHaveTextContent('/panier')
  })
})
