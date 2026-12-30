import { render } from '@testing-library/react'
import type { ReactElement } from 'react'
import { MemoryRouter, Route, Routes } from 'react-router'
import { vi } from 'vitest'
import { AuthContext, type AuthContextValue, type Customer } from '../auth/authContext'
import type { Cart } from '../cart/cart'
import { CartProvider } from '../cart/CartProvider'
import { CurrentLocation } from './CurrentLocation'

export const customer: Customer = { id: 'client-1', displayName: 'demo-client', accessToken: 'jeton' }

/** Clé sous laquelle CartProvider range le panier : un test y dépose le panier de départ. */
export const CART_STORAGE_KEY = 'goodfood.cart'

export function signedIn(overrides: Partial<AuthContextValue> = {}): AuthContextValue {
  return { customer, ready: true, login: vi.fn(), logout: vi.fn(), ...overrides }
}

interface PageOptions {
  /** Adresse ouverte au départ. */
  at: string
  /** Motif de la route de la page, par exemple /restaurants/:restaurantId. */
  path: string
  auth?: AuthContextValue
  cart?: Cart
}

/**
 * Rend une page comme dans le site : connexion, panier et routeur ; toute autre adresse affiche où l'on est arrivé.
 * `renewToken` donne un nouveau jeton à la page ouverte, comme toutes les 5 minutes dans le site.
 */
export function renderPage(page: ReactElement, { at, path, auth = signedIn(), cart }: PageOptions) {
  if (cart) {
    localStorage.setItem(CART_STORAGE_KEY, JSON.stringify(cart))
  }
  const inSite = (currentAuth: AuthContextValue) => (
    <AuthContext.Provider value={currentAuth}>
      <CartProvider>
        <MemoryRouter initialEntries={[at]}>
          <Routes>
            <Route path={path} element={page} />
            <Route path="*" element={<CurrentLocation />} />
          </Routes>
        </MemoryRouter>
      </CartProvider>
    </AuthContext.Provider>
  )
  const { rerender, unmount } = render(inSite(auth))
  const renewToken = (accessToken: string) => rerender(inSite(signedIn({ customer: { ...customer, accessToken } })))
  return { renewToken, unmount }
}

type Reply = Response | (() => Response)

/**
 * Remplace la gateway : chaque chemin (sans l'adresse de la gateway) rend la réponse prévue, ou les
 * réponses prévues l'une après l'autre ; la dernière se répète. Un chemin imprévu fait échouer le test.
 */
export function stubGateway(routes: Record<string, Reply | Reply[]>) {
  const served = new Map<string, number>()
  const fetchMock = vi.fn<(url: string, init?: RequestInit) => Promise<Response>>(async (url) => {
    const path = url.replace('http://gateway.test', '')
    const planned = routes[path]
    if (planned === undefined) {
      throw new Error(`Appel imprévu à la gateway : ${path}`)
    }
    const replies = Array.isArray(planned) ? planned : [planned]
    const count = served.get(path) ?? 0
    served.set(path, count + 1)
    const reply = replies[Math.min(count, replies.length - 1)]
    // Un Response ne se lit qu'une fois : une réponse répétée doit être recopiée.
    return typeof reply === 'function' ? reply() : reply.clone()
  })
  vi.stubGlobal('fetch', fetchMock)
  return fetchMock
}
