import type { User } from 'oidc-client-ts'
import { useEffect } from 'react'
import { useNavigate } from 'react-router'
import type { SigninState } from '../auth/authContext'
import { userManager } from '../auth/userManager'
import { safeReturnTo, type LoginPageState } from '../auth/returnTo'
import { Loading } from '../components/Loading'

// Le code reçu de Keycloak ne s'échange qu'une fois. React lance l'effet deux fois en développement
// (StrictMode) : le second appel reprend la promesse du premier au lieu d'échouer.
let pendingCallback: Promise<User | undefined> | null = null

/** Retour de Keycloak : échange le code contre le jeton, puis ramène la personne où elle allait. */
export function CallbackPage() {
  const navigate = useNavigate()

  useEffect(() => {
    pendingCallback ??= userManager.signinCallback()
    pendingCallback.then(
      (user) => {
        pendingCallback = null
        const state = user?.state as SigninState | undefined
        navigate(safeReturnTo(state?.returnTo), { replace: true })
      },
      () => {
        pendingCallback = null
        const failure: LoginPageState = { failure: 'La connexion a échoué. Réessayez.' }
        navigate('/connexion', { replace: true, state: failure })
      },
    )
  }, [navigate])

  return <Loading label="Connexion en cours" />
}
