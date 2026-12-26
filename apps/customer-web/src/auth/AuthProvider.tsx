import type { User, UserManager } from 'oidc-client-ts'
import { useEffect, useMemo, useState, type ReactNode } from 'react'
import { AuthContext, type AuthContextValue, type Customer, type SigninState } from './authContext'
import { userManager as defaultUserManager } from './userManager'

function toCustomer(user: User | null): Customer | null {
  if (!user || user.expired) {
    return null
  }
  return {
    id: user.profile.sub,
    displayName: user.profile.preferred_username ?? user.profile.name ?? 'Client',
    accessToken: user.access_token,
  }
}

export function AuthProvider({ children, manager = defaultUserManager }: { children: ReactNode; manager?: UserManager }) {
  const [customer, setCustomer] = useState<Customer | null>(null)
  const [ready, setReady] = useState(false)

  useEffect(() => {
    let active = true
    manager.getUser().then((user) => {
      if (active) {
        setCustomer(toCustomer(user))
        setReady(true)
      }
    })

    const signedIn = (user: User) => setCustomer(toCustomer(user))
    const signedOut = () => setCustomer(null)
    const stopListeningLoaded = manager.events.addUserLoaded(signedIn)
    const stopListeningUnloaded = manager.events.addUserUnloaded(signedOut)
    // Renouvellement impossible (session Keycloak finie) : le jeton expire, la personne se reconnecte.
    const stopListeningExpired = manager.events.addAccessTokenExpired(signedOut)
    return () => {
      active = false
      stopListeningLoaded()
      stopListeningUnloaded()
      stopListeningExpired()
    }
  }, [manager])

  const value = useMemo<AuthContextValue>(
    () => ({
      customer,
      ready,
      login: (returnTo) => manager.signinRedirect({ state: { returnTo } satisfies SigninState }),
      logout: () => manager.signoutRedirect(),
    }),
    [customer, ready, manager],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}
