import { useEffect, useState } from 'react'
import { deliveriesApi, type MissionStatus, type Position, type Route, type Tracking } from '../api/deliveries'
import { ApiError } from '../api/http'
import { useLatestToken } from '../api/useApiData'

/** Délai avant de reprendre le suivi quand le flux s'est fermé. */
export const RECONNECT_DELAY_MS = 3000

/** Delivery refuse le suivi à cette personne. Toute autre erreur peut passer, même un 401 : le tour suivant lit le jeton neuf. */
const isForbidden = (error: unknown) => error instanceof ApiError && error.status === 403

const wait = (delayMs: number) => new Promise((resolve) => setTimeout(resolve, delayMs))

interface CourierTracking {
  missionStatus: MissionStatus | undefined
  /** Dernière position du livreur ; null s'il n'en a pas encore envoyé, ou une fois la commande livrée. */
  position: Position | null
  route: Route | undefined
}

/**
 * Suit le livreur d'une commande tant que `followed` est vrai : lit l'état, puis le flux que Delivery garde ouvert. Le flux
 * se ferme à chaque expiration du jeton, ou sur une panne : tout reprend alors 3 secondes plus tard. Si le flux ne s'ouvre
 * pas, l'état est donc quand même relu à intervalle régulier (décision D-04 du livret).
 */
export function useCourierTracking(orderId: string, followed: boolean): CourierTracking {
  const token = useLatestToken()
  const [tracking, setTracking] = useState<Tracking>()
  const [route, setRoute] = useState<Route>()

  useEffect(() => {
    if (!followed) return
    const leaving = new AbortController()
    const { signal } = leaving
    let routeKnown = false

    const followCourier = async () => {
      while (!signal.aborted) {
        try {
          const current = await deliveriesApi.tracking(orderId, token.current, signal)
          setTracking(current)
          if (!routeKnown) {
            setRoute(await deliveriesApi.route(current.deliveryId, token.current, signal))
            routeKnown = true
          }
          for await (const latest of deliveriesApi.follow(orderId, token.current, signal)) {
            setTracking(latest)
            if (latest.status === 'DELIVERED') return
          }
        } catch (failure) {
          if (isForbidden(failure)) return
        }
        await wait(RECONNECT_DELAY_MS)
      }
    }

    void followCourier()
    return () => leaving.abort()
  }, [orderId, followed, token])

  const missionStatus = tracking?.status
  const onTheWay = followed && missionStatus !== 'DELIVERED'
  return { missionStatus, position: onTheWay ? (tracking?.lastPosition ?? null) : null, route }
}
