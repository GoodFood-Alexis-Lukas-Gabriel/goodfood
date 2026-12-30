import { createContext, useContext } from 'react'

/** La personne connectée, telle que le site s'en sert. */
export interface Customer {
  /** Identifiant Keycloak (claim sub) : Order range les commandes sous cet identifiant. */
  id: string
  displayName: string
  accessToken: string
}

/** Ce que la page de connexion range dans la demande, pour revenir où la personne allait. */
export interface SigninState {
  returnTo: string
}

export interface AuthContextValue {
  customer: Customer | null
  /** Faux tant que le site ne sait pas encore si quelqu'un est connecté. */
  ready: boolean
  login: (returnTo: string) => Promise<void>
  logout: () => Promise<void>
}

export const AuthContext = createContext<AuthContextValue | null>(null)

export function useAuth(): AuthContextValue {
  const value = useContext(AuthContext)
  if (!value) {
    throw new Error('useAuth doit être appelé sous <AuthProvider>.')
  }
  return value
}

/** La personne connectée, dans une page que RequireAuth protège : elle existe forcément. */
export function useCustomer(): Customer {
  const { customer } = useAuth()
  if (!customer) {
    throw new Error('useCustomer doit être appelé dans une page protégée par <RequireAuth>.')
  }
  return customer
}
