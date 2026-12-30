import { useLocation } from 'react-router'
import { ApiError, errorMessage } from '../api/http'
import { useAuth } from '../auth/authContext'

/** Affiche une erreur en clair, avec le geste qui permet d'en sortir : réessayer ou se reconnecter. */
export function ErrorMessage({ error, onRetry }: { error: unknown; onRetry?: () => void }) {
  const { login } = useAuth()
  const location = useLocation()
  const sessionExpired = error instanceof ApiError && error.status === 401

  return (
    <div className="error" role="alert">
      <p>{errorMessage(error)}</p>
      {sessionExpired ? (
        <button type="button" onClick={() => login(location.pathname + location.search)}>
          Se reconnecter
        </button>
      ) : (
        onRetry && (
          <button type="button" onClick={onRetry}>
            Réessayer
          </button>
        )
      )}
    </div>
  )
}
