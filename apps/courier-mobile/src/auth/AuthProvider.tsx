import type { User } from 'oidc-client-ts'
import { useEffect, useMemo, useState, type ReactNode } from 'react'
import { withTimeLimit } from '../api/timeLimit'
import { AuthContext, type AuthContextValue, type Courier } from './authContext'
import { expectLoginReturn, onLoginReturn } from './loginReturn'
import { endSession } from './session'
import { userManager } from './userManager'

const LOGIN_FAILED = 'La connexion n’a pas abouti. Vérifiez votre réseau, puis réessayez.'
const SESSION_ENDED = 'Votre connexion est terminée. Reconnectez-vous pour continuer.'

function toCourier({ profile }: User): Courier {
  return { id: profile.sub, displayName: profile.name ?? profile.preferred_username ?? 'Livreur' }
}

/**
 * Qui est connecté. Contrairement au site, un jeton expiré ne déconnecte personne : l'appli le renouvelle au prochain
 * appel, et seul un refus de Keycloak ramène à la connexion (session.ts).
 */
export function AuthProvider({ children }: { children: ReactNode }) {
  const [courier, setCourier] = useState<Courier | null>(null)
  const [notice, setNotice] = useState<string | null>(null)

  useEffect(() => {
    const stopListeningLoaded = userManager.events.addUserLoaded((user) => {
      setCourier(toCourier(user))
      setNotice(null)
    })
    const stopListeningUnloaded = userManager.events.addUserUnloaded(() => {
      setCourier(null)
      setNotice(SESSION_ENDED)
    })
    return () => {
      stopListeningLoaded()
      stopListeningUnloaded()
    }
  }, [])

  useEffect(
    () =>
      onLoginReturn((returnUrl) => {
        withTimeLimit(userManager.signinRedirectCallback(returnUrl)).catch(() => setNotice(LOGIN_FAILED))
      }),
    [],
  )

  const value = useMemo<AuthContextValue>(
    () => ({
      courier,
      notice,
      login: async () => {
        setNotice(null)
        expectLoginReturn()
        await withTimeLimit(userManager.signinRedirect()).catch(() => setNotice(LOGIN_FAILED))
      },
      logout: async () => {
        await endSession()
        setNotice(null)
      },
    }),
    [courier, notice],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}
