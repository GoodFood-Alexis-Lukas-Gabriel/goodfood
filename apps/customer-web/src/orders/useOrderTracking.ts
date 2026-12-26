import { useEffect, useState } from 'react'
import { ApiError } from '../api/http'
import { ordersApi, type Order } from '../api/orders'
import { useLatestToken } from '../api/useApiData'
import { isFinal } from './orderStatus'

/** Délai entre deux lectures de la commande. */
export const REFRESH_INTERVAL_MS = 3000

/** Erreurs qui ne passeront pas en relisant : la commande n'existe pas, ou pas pour cette personne. */
function isPermanent(error: unknown): boolean {
  return error instanceof ApiError && (error.status === 401 || error.status === 403 || error.status === 404)
}

interface OrderTracking {
  order: Order | undefined
  /** Dernière erreur de lecture ; une erreur passagère n'arrête pas le suivi. */
  error: unknown
}

/**
 * Suit une commande : la relit toutes les 3 secondes, jusqu'à ce qu'elle soit livrée ou annulée.
 * Order ne pousse pas les changements de statut au navigateur : relire est le seul moyen de les voir.
 */
export function useOrderTracking(orderId: string): OrderTracking {
  const token = useLatestToken()
  const [order, setOrder] = useState<Order>()
  const [error, setError] = useState<unknown>()

  useEffect(() => {
    let stopped = false
    let timer: ReturnType<typeof setTimeout> | undefined

    const readOrder = async () => {
      let keepTracking = true
      try {
        const latest = await ordersApi.get(orderId, token.current)
        if (stopped) return
        setOrder(latest)
        setError(undefined)
        keepTracking = !isFinal(latest.status)
      } catch (failure) {
        if (stopped) return
        setError(failure)
        keepTracking = !isPermanent(failure)
      }
      if (keepTracking) {
        timer = setTimeout(readOrder, REFRESH_INTERVAL_MS)
      }
    }

    void readOrder()
    return () => {
      stopped = true
      clearTimeout(timer)
    }
  }, [orderId, token])

  return { order, error }
}
