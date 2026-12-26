import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { User, UserManager } from 'oidc-client-ts'
import { describe, expect, it, vi } from 'vitest'
import { AuthProvider } from './AuthProvider'
import { useAuth } from './authContext'

type Listener = (user?: User) => void

/** Un UserManager d'oidc-client-ts réduit à ce qu'AuthProvider lui demande ; ses événements se déclenchent à la main. */
function fakeManager(user: Partial<User> | null) {
  const listeners: Record<string, Listener[]> = { loaded: [], unloaded: [], expired: [] }
  const listen = (name: string) => (listener: Listener) => {
    listeners[name].push(listener)
    return () => {
      listeners[name] = listeners[name].filter((l) => l !== listener)
    }
  }
  const manager = {
    getUser: vi.fn().mockResolvedValue(user),
    signinRedirect: vi.fn().mockResolvedValue(undefined),
    signoutRedirect: vi.fn().mockResolvedValue(undefined),
    events: {
      addUserLoaded: listen('loaded'),
      addUserUnloaded: listen('unloaded'),
      addAccessTokenExpired: listen('expired'),
    },
  }
  const fire = (name: string, value?: Partial<User>) => act(() => listeners[name].forEach((l) => l(value as User)))
  return { manager: manager as unknown as UserManager, mock: manager, fire }
}

const keycloakUser: Partial<User> = {
  expired: false,
  access_token: 'jeton-keycloak',
  profile: { sub: 'client-1', preferred_username: 'demo-client' } as User['profile'],
}

function Probe() {
  const { customer, ready, login, logout } = useAuth()
  if (!ready) return <p>Pas prêt</p>
  return (
    <div>
      <p>{customer ? `${customer.displayName} (${customer.id}) ${customer.accessToken}` : 'Personne'}</p>
      <button type="button" onClick={() => void login('/panier')}>
        Connexion
      </button>
      <button type="button" onClick={() => void logout()}>
        Déconnexion
      </button>
    </div>
  )
}

function renderWith(manager: UserManager) {
  render(
    <AuthProvider manager={manager}>
      <Probe />
    </AuthProvider>,
  )
}

describe('AuthProvider', () => {
  it('reprend la personne déjà connectée, avec son identifiant Keycloak et son jeton', async () => {
    renderWith(fakeManager(keycloakUser).manager)

    expect(await screen.findByText('demo-client (client-1) jeton-keycloak')).toBeInTheDocument()
  })

  it("ne garde pas une session dont le jeton a expiré", async () => {
    renderWith(fakeManager({ ...keycloakUser, expired: true }).manager)

    expect(await screen.findByText('Personne')).toBeInTheDocument()
  })

  it('suit la connexion, puis la fin de la session', async () => {
    const { manager, fire } = fakeManager(null)
    renderWith(manager)
    expect(await screen.findByText('Personne')).toBeInTheDocument()

    fire('loaded', keycloakUser)
    expect(screen.getByText(/demo-client/)).toBeInTheDocument()

    fire('expired')
    expect(screen.getByText('Personne')).toBeInTheDocument()

    fire('loaded', keycloakUser)
    fire('unloaded')
    expect(screen.getByText('Personne')).toBeInTheDocument()
  })

  it('connecte par Keycloak en gardant la page où revenir, et déconnecte', async () => {
    const { manager, mock } = fakeManager(null)
    renderWith(manager)
    const user = userEvent.setup()

    await user.click(await screen.findByRole('button', { name: 'Connexion' }))
    expect(mock.signinRedirect).toHaveBeenCalledWith({ state: { returnTo: '/panier' } })

    await user.click(screen.getByRole('button', { name: 'Déconnexion' }))
    expect(mock.signoutRedirect).toHaveBeenCalled()
  })
})
