import { render, screen } from '@testing-library/react'
import { MemoryRouter, Route, Routes, useLocation } from 'react-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { LoginPageState } from '../auth/returnTo'
import { userManager } from '../auth/userManager'
import { CurrentLocation } from '../test/CurrentLocation'
import { CallbackPage } from './CallbackPage'

function LoginProbe() {
  const state = useLocation().state as LoginPageState | null
  return <p>Connexion : {state?.failure}</p>
}

function renderCallback() {
  render(
    <MemoryRouter initialEntries={['/connexion/retour?code=abc&state=xyz']}>
      <Routes>
        <Route path="/connexion/retour" element={<CallbackPage />} />
        <Route path="/connexion" element={<LoginProbe />} />
        <Route path="*" element={<CurrentLocation />} />
      </Routes>
    </MemoryRouter>,
  )
}

afterEach(() => {
  vi.restoreAllMocks()
})

describe('CallbackPage', () => {
  it('échange le code, puis ramène la personne à la page demandée', async () => {
    const callback = vi.spyOn(userManager, 'signinCallback').mockResolvedValue({ state: { returnTo: '/commandes/42' } } as never)
    renderCallback()

    expect(screen.getByRole('status')).toHaveTextContent('Connexion en cours')
    expect(await screen.findByTestId('location')).toHaveTextContent('/commandes/42')
    expect(callback).toHaveBeenCalledTimes(1)
  })

  it("ne suit pas une page de retour hors du site", async () => {
    vi.spyOn(userManager, 'signinCallback').mockResolvedValue({ state: { returnTo: '//exemple.com' } } as never)
    renderCallback()

    expect(await screen.findByTestId('location')).toHaveTextContent(/^\/$/)
  })

  it('revient à la connexion avec un message si Keycloak refuse le code', async () => {
    vi.spyOn(userManager, 'signinCallback').mockRejectedValue(new Error('invalid_grant'))
    renderCallback()

    expect(await screen.findByText('Connexion : La connexion a échoué. Réessayez.')).toBeInTheDocument()
  })
})
