import { useCallback, useEffect, useRef, useState } from 'react'
import { useCustomer } from '../auth/authContext'

interface ApiData<T> {
  data: T | undefined
  error: unknown
  loading: boolean
  reload: () => void
}

/** Réponse reçue, avec la demande à laquelle elle répond. */
interface Answer<T> {
  request: string
  data?: T
  error?: unknown
}

/**
 * Le dernier jeton de la personne, lisible depuis un effet sans le relancer : le jeton est renouvelé
 * toutes les 5 minutes, et ce renouvellement ne doit pas recharger la page.
 */
export function useLatestToken() {
  const { accessToken } = useCustomer()
  const token = useRef(accessToken)
  useEffect(() => {
    token.current = accessToken
  }, [accessToken])
  return token
}

/**
 * Charge une donnée avec le jeton de la personne connectée, et la recharge quand `key` change.
 * `load` ne doit dépendre que de `key` : la page n'a pas à la mémoriser.
 */
export function useApiData<T>(key: string, load: (token: string) => Promise<T>): ApiData<T> {
  const token = useLatestToken()
  const latestLoad = useRef(load)
  const [attempt, setAttempt] = useState(0)
  const [answer, setAnswer] = useState<Answer<T>>()
  // Chaque clé et chaque nouvel essai font une demande à part : tant que sa réponse n'est pas
  // arrivée, la page charge.
  const request = `${key}#${attempt}`

  useEffect(() => {
    latestLoad.current = load
  }, [load])

  useEffect(() => {
    // Une réponse arrivée après un changement de page ou de clé ne doit pas écraser la nouvelle.
    let current = true
    latestLoad.current(token.current).then(
      (data) => current && setAnswer({ request, data }),
      (error: unknown) => current && setAnswer({ request, error }),
    )
    return () => {
      current = false
    }
  }, [request, token])

  const reload = useCallback(() => setAttempt((count) => count + 1), [])
  const answered = answer?.request === request
  return {
    data: answered ? answer.data : undefined,
    error: answered ? answer.error : undefined,
    loading: !answered,
    reload,
  }
}
