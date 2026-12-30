import { useEffect, useState } from 'react'

/** Âge à partir duquel une position n'est plus « en direct » (décision D-49 du livret, à régler avec l'appli du livreur). */
export const LIVE_LIMIT_MS = 30_000

/** L'âge se recalcule chaque seconde : quand le livreur se tait, aucun message ne vient dire que sa position vieillit. */
export function useIsLive(recordedAt: string | undefined): boolean {
  const [now, setNow] = useState(Date.now)
  useEffect(() => {
    const clock = setInterval(() => setNow(Date.now()), 1000)
    return () => clearInterval(clock)
  }, [])
  return recordedAt !== undefined && now - Date.parse(recordedAt) < LIVE_LIMIT_MS
}
