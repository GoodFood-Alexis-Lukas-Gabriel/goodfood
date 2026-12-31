import { createContext, useContext } from 'react'

export interface Courier {
  /** Identifiant Keycloak (claim sub) : Delivery range les courses sous cet identifiant. */
  id: string
  displayName: string
}

export interface AuthContextValue {
  courier: Courier | null
  /** Ce que l'écran de connexion doit expliquer : une connexion qui n'a pas abouti, ou qui s'est terminée. */
  notice: string | null
  login: () => Promise<void>
  /** Échoue quand Keycloak ne répond pas : la personne reste alors connectée (endSession). */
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
