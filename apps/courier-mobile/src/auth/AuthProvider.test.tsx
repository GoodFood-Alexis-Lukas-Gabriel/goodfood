import { App } from '@capacitor/app'
import { Browser } from '@capacitor/browser'
import { act, cleanup, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { StrictMode, useState } from 'react'
import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import { get } from '../api/gateway'
import { RESPONSE_TIME_LIMIT_MS } from '../api/timeLimit'
import { networkDown, newToken, noAnswer, problem, refusedByKeycloak, REVOCATION, signIn, stubGoodFood, TOKEN, TOKEN_LIFETIME_S } from '../test/goodfood'
import { useAuth } from './authContext'
import { AuthProvider } from './AuthProvider'
import { userManager } from './userManager'

// Un plugin de Capacitor crée ses fonctions à l'appel : Vitest ne sait pas les remplacer tout seul.
vi.mock('@capacitor/browser', () => ({ Browser: { open: vi.fn() } }))
vi.mock('@capacitor/app', () => ({ App: { addListener: vi.fn(), getLaunchUrl: vi.fn() } }))

let returnToApp: (url: string) => void

function launchApp({ launchUrl }: { launchUrl?: string } = {}) {
  vi.mocked(App.getLaunchUrl).mockResolvedValue(launchUrl ? { url: launchUrl } : undefined)
  vi.mocked(App.addListener).mockImplementation((async (_event: string, listener: (event: { url: string }) => void) => {
    returnToApp = (url) => listener({ url })
    return { remove: async () => {} }
  }) as typeof App.addListener)
  render(
    <StrictMode>
      <AuthProvider>
        <WhoIsSignedIn />
      </AuthProvider>
    </StrictMode>,
  )
}

function WhoIsSignedIn() {
  const { courier, notice, login, logout } = useAuth()
  const [stillSignedIn, setStillSignedIn] = useState(false)
  return (
    <>
      <p>{courier ? `Connecté : ${courier.displayName}` : 'Personne'}</p>
      <p role="status">{stillSignedIn ? 'déconnexion refusée' : notice}</p>
      <button onClick={login}>Se connecter</button>
      <button onClick={() => logout().catch(() => setStillSignedIn(true))}>Se déconnecter</button>
    </>
  )
}

/** Appuie sur « Se connecter », et rend l'adresse par laquelle Keycloak ramènerait à l'appli. */
async function openKeycloakPage() {
  vi.mocked(Browser.open).mockClear()
  await userEvent.click(screen.getByRole('button', { name: 'Se connecter' }))
  // La page ne s'ouvre pas pendant l'appui : l'appli calcule d'abord l'adresse et son code de vérification.
  await vi.waitFor(() => expect(Browser.open).toHaveBeenCalled())
  const { url } = vi.mocked(Browser.open).mock.lastCall![0]
  return `goodfood://callback?state=${new URL(url).searchParams.get('state')}&code=code-de-keycloak`
}

beforeEach(() => localStorage.clear())
afterEach(async () => {
  vi.useRealTimers()
  await act(() => userManager.removeUser())
  vi.unstubAllGlobals()
})

test('la page de Keycloak s’ouvre dans le navigateur du téléphone, et le retour connecte le livreur', async () => {
  const goodfood = stubGoodFood({ [TOKEN]: newToken('jeton-1') })
  launchApp()
  const returnUrl = await openKeycloakPage()
  returnToApp(returnUrl)
  expect(await screen.findByText('Connecté : Nora Lambert')).toBeInTheDocument()
  expect(goodfood.calls(TOKEN)).toHaveLength(1)
})

test('appli relancée par l’adresse de retour, reçue deux fois : une seule connexion, sans message d’échec', async () => {
  const goodfood = stubGoodFood({ [TOKEN]: newToken('jeton-1') })
  launchApp()
  const returnUrl = await openKeycloakPage()
  cleanup()
  launchApp({ launchUrl: returnUrl })
  returnToApp(returnUrl)
  expect(await screen.findByText('Connecté : Nora Lambert')).toBeInTheDocument()
  expect(goodfood.calls(TOKEN)).toHaveLength(1)
  expect(screen.getByRole('status')).toBeEmptyDOMElement()
})

test('le jeton reste en mémoire : le téléphone n’en garde rien', async () => {
  stubGoodFood({ [TOKEN]: newToken('jeton-1') })
  launchApp()
  returnToApp(await openKeycloakPage())
  await screen.findByText('Connecté : Nora Lambert')
  const keptByPhone = JSON.stringify([Object.entries(localStorage), Object.entries(sessionStorage)])
  expect(keptByPhone).not.toMatch(/jeton|rafraichissement|code-de-keycloak/)
})

test('jeton expiré sans réseau : l’appli ne l’a pas renouvelé d’avance, et le livreur reste connecté', async () => {
  vi.useFakeTimers()
  const goodfood = stubGoodFood({ [TOKEN]: networkDown })
  launchApp()
  await act(() => signIn())
  await act(() => vi.advanceTimersByTimeAsync(2 * TOKEN_LIFETIME_S * 1000))
  expect(goodfood.calls(TOKEN)).toHaveLength(0)
  expect(screen.getByText('Connecté : Nora Lambert')).toBeInTheDocument()
})

test('appli rouverte plus tard avec l’adresse d’une ancienne connexion : ni connexion, ni message d’échec', async () => {
  const goodfood = stubGoodFood({ [TOKEN]: newToken('jeton-1') })
  launchApp()
  const oldReturnUrl = await openKeycloakPage()
  returnToApp(oldReturnUrl)
  await screen.findByText('Connecté : Nora Lambert')
  await act(() => userManager.removeUser())
  returnToApp(await openKeycloakPage())
  await screen.findByText('Connecté : Nora Lambert')
  cleanup()
  await userManager.removeUser()

  launchApp({ launchUrl: oldReturnUrl })
  await act(async () => {})
  expect(screen.getByText('Personne')).toBeInTheDocument()
  expect(screen.getByRole('status')).toBeEmptyDOMElement()
  expect(goodfood.calls(TOKEN)).toHaveLength(2)
})

test('une adresse qui n’est pas celle du retour de connexion est ignorée', async () => {
  stubGoodFood({ [TOKEN]: newToken('jeton-1') })
  launchApp()
  const returnUrl = await openKeycloakPage()
  returnToApp('goodfood://autre?state=inconnu')
  expect(screen.getByRole('status')).toBeEmptyDOMElement()
  returnToApp(returnUrl)
  expect(await screen.findByText('Connecté : Nora Lambert')).toBeInTheDocument()
})

test('connexion commencée mais perdue par le téléphone : l’appli propose de réessayer', async () => {
  stubGoodFood({})
  launchApp()
  await openKeycloakPage()
  returnToApp('goodfood://callback?state=inconnu&code=code-de-keycloak')
  expect(await screen.findByText(/n’a pas abouti/)).toBeInTheDocument()
  await act(() => signIn())
  expect(screen.getByRole('status')).toBeEmptyDOMElement()
})

test('Keycloak injoignable au moment de se connecter : l’appli propose de réessayer', async () => {
  vi.spyOn(userManager, 'signinRedirect').mockRejectedValueOnce(new TypeError('Failed to fetch'))
  launchApp()
  await userEvent.click(screen.getByRole('button', { name: 'Se connecter' }))
  expect(await screen.findByText(/n’a pas abouti/)).toBeInTheDocument()
  await act(() => signIn())
  expect(screen.getByRole('status')).toBeEmptyDOMElement()
})

test('Keycloak ne renouvelle plus la connexion : retour à la connexion, avec la raison', async () => {
  stubGoodFood({ 'GET /x': problem(401), [TOKEN]: refusedByKeycloak })
  launchApp()
  await act(() => signIn())
  expect(screen.getByText('Connecté : Nora Lambert')).toBeInTheDocument()
  await act(() => get('/x').catch(() => {}))
  expect(screen.getByText('Personne')).toBeInTheDocument()
  expect(screen.getByText(/connexion est terminée/)).toBeInTheDocument()
})

test.each([
  ['', () => new Response('', { status: 200, headers: { 'Content-Type': 'text/plain' } })],
  [', même si la session était déjà finie', () => Response.json({ error: 'invalid_token' }, { status: 400 })],
])('se déconnecter ferme la session chez Keycloak%s, sans message', async (_, revocation) => {
  const goodfood = stubGoodFood({ [REVOCATION]: revocation })
  launchApp()
  await act(() => signIn())
  await userEvent.click(screen.getByRole('button', { name: 'Se déconnecter' }))
  expect(await screen.findByText('Personne')).toBeInTheDocument()
  expect(screen.getByRole('status')).toBeEmptyDOMElement()
  expect(goodfood.calls(REVOCATION)).toHaveLength(1)
})

test('sans réseau, la déconnexion est refusée : la session resterait ouverte chez Keycloak', async () => {
  stubGoodFood({ [REVOCATION]: networkDown })
  launchApp()
  await act(() => signIn())
  await userEvent.click(screen.getByRole('button', { name: 'Se déconnecter' }))
  expect(await screen.findByText('déconnexion refusée')).toBeInTheDocument()
  expect(screen.getByText('Connecté : Nora Lambert')).toBeInTheDocument()
})

test('Keycloak en panne : la déconnexion est refusée aussi', async () => {
  stubGoodFood({ [REVOCATION]: () => Response.json({ error: 'unknown_error' }, { status: 500 }) })
  launchApp()
  await act(() => signIn())
  await userEvent.click(screen.getByRole('button', { name: 'Se déconnecter' }))
  expect(await screen.findByText('déconnexion refusée')).toBeInTheDocument()
})

test('Keycloak muet : la déconnexion rend la main au bout du délai', async () => {
  vi.useFakeTimers()
  stubGoodFood({ [REVOCATION]: noAnswer })
  launchApp()
  await act(() => signIn())
  act(() => screen.getByRole('button', { name: 'Se déconnecter' }).click())
  await act(() => vi.advanceTimersByTimeAsync(RESPONSE_TIME_LIMIT_MS))
  expect(screen.getByText('déconnexion refusée')).toBeInTheDocument()
})

/** Un livreur se déconnecte pendant que Keycloak prépare son nouveau jeton. Rend de quoi faire arriver ce jeton. */
async function signOutDuringRenewal() {
  let answerRenewal = () => {}
  const lateToken = () => new Promise<Response>((resolve) => (answerRenewal = () => resolve(newToken('jeton-2')() as Response)))
  const goodfood = stubGoodFood({ 'GET /x': problem(401), [TOKEN]: lateToken, [REVOCATION]: () => new Response('', { status: 200 }) })
  launchApp()
  await act(() => signIn())
  const refusedCall = get('/x').catch(() => {})
  await vi.waitFor(() => expect(goodfood.calls(TOKEN)).toHaveLength(1))
  return { refusedCall, tokenArrives: () => act(async () => answerRenewal()) }
}
const signOut = () => act(async () => screen.getByRole('button', { name: 'Se déconnecter' }).click())

test('jeton demandé avant la déconnexion et arrivé après : il ne reconnecte pas le livreur', async () => {
  const { refusedCall, tokenArrives } = await signOutDuringRenewal()
  await signOut()
  expect(screen.getByText('Personne')).toBeInTheDocument()
  await tokenArrives()
  await refusedCall
  expect(screen.getByText('Personne')).toBeInTheDocument()
  expect(await userManager.getUser()).toBeNull()
})

test('jeton que l’appli n’attendait plus, arrivé après la déconnexion : il ne reconnecte pas le livreur', async () => {
  vi.useFakeTimers()
  const { refusedCall, tokenArrives } = await signOutDuringRenewal()
  await act(() => vi.advanceTimersByTimeAsync(RESPONSE_TIME_LIMIT_MS))
  await refusedCall
  await signOut()
  await tokenArrives()
  await act(() => vi.advanceTimersByTimeAsync(0))
  expect(screen.getByText('Personne')).toBeInTheDocument()
  expect(await userManager.getUser()).toBeNull()
})
