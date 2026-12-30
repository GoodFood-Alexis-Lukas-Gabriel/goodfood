import { useState } from 'react'
import { Navigate, useLocation, useSearchParams } from 'react-router'
import { useAuth } from '../auth/authContext'
import { safeReturnTo, type LoginPageState } from '../auth/returnTo'
import { Loading } from '../components/Loading'

export function LoginPage() {
  const { customer, ready, login } = useAuth()
  const [searchParams] = useSearchParams()
  const failure = (useLocation().state as LoginPageState | null)?.failure
  const [redirecting, setRedirecting] = useState(false)
  const returnTo = safeReturnTo(searchParams.get('retour'))

  if (!ready) {
    return <Loading label="Vérification de la connexion" />
  }
  if (customer) {
    return <Navigate to={returnTo} replace />
  }

  const signIn = () => {
    setRedirecting(true)
    void login(returnTo)
  }

  return (
    <section className="card login">
      <h1>Connexion</h1>
      <p>Connectez-vous pour choisir un restaurant, composer votre panier et suivre vos commandes.</p>
      {failure && (
        <p className="error" role="alert">
          {failure}
        </p>
      )}
      <button type="button" className="primary" onClick={signIn} disabled={redirecting}>
        {redirecting ? 'Redirection…' : 'Se connecter'}
      </button>
    </section>
  )
}
