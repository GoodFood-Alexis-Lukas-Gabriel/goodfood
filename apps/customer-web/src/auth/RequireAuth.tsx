import { Navigate, Outlet, useLocation } from 'react-router'
import { Loading } from '../components/Loading'
import { useAuth } from './authContext'

/** Les pages qu'elle entoure exigent une personne connectée ; sinon, direction la page de connexion. */
export function RequireAuth() {
  const { customer, ready } = useAuth()
  const location = useLocation()

  if (!ready) {
    return <Loading label="Vérification de la connexion" />
  }
  if (!customer) {
    const returnTo = location.pathname + location.search
    return <Navigate to={`/connexion?retour=${encodeURIComponent(returnTo)}`} replace />
  }
  return <Outlet />
}
