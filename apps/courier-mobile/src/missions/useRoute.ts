import { useEffect, useState } from 'react'
import type { Route } from '../api/contract'
import { readRoute } from '../api/missions'

const RETRY_DELAY_MS = 5_000

/** Le trajet d'une course en cours, redemandé tant que Delivery ne l'a pas donné. Il ne change pas ensuite. */
export function useRoute(missionId: string): Route | undefined {
  const [route, setRoute] = useState<Route>()
  useEffect(() => {
    let isStopped = false
    let retry: ReturnType<typeof setTimeout> | undefined
    const load = async () => {
      try {
        const loaded = await readRoute(missionId)
        if (!isStopped) setRoute(loaded)
      } catch {
        if (!isStopped) retry = setTimeout(load, RETRY_DELAY_MS)
      }
    }
    void load()
    return () => {
      isStopped = true
      clearTimeout(retry)
    }
  }, [missionId])
  return route
}
