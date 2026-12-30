import { useEffect, useState } from 'react'
import type { Position, Route } from '../api/deliveries'
import { formatTime } from '../format'
import { CourierMap } from './CourierMap'

/** Âge à partir duquel une position n'est plus « en direct » (décision D-49 du livret, à régler avec l'appli du livreur). */
export const LIVE_LIMIT_MS = 30_000

/** L'âge se recalcule chaque seconde : quand le livreur se tait, aucun message ne vient dire que sa position vieillit. */
function useIsLive(recordedAt: string): boolean {
  const [now, setNow] = useState(Date.now)
  useEffect(() => {
    const clock = setInterval(() => setNow(Date.now()), 1000)
    return () => clearInterval(clock)
  }, [])
  return now - Date.parse(recordedAt) < LIVE_LIMIT_MS
}

function FreshnessBadge({ live, recordedAt }: { live: boolean; recordedAt: string }) {
  const time = <time dateTime={recordedAt}>{formatTime(recordedAt)}</time>
  return live ? (
    <p className="freshness">
      <strong className="live">En direct</strong> {time}
    </p>
  ) : (
    <p className="freshness">
      <strong>Hors direct</strong> <span>Dernière position à {time}</span>
    </p>
  )
}

interface CourierPositionProps {
  position: Position
  /** Absent tant que Delivery ne l'a pas donné : le badge s'affiche alors seul. */
  route: Route | undefined
}

/** Où est le livreur, et si cette position est à jour. */
export function CourierPosition({ position, route }: CourierPositionProps) {
  const live = useIsLive(position.recordedAt)
  const badge = <FreshnessBadge live={live} recordedAt={position.recordedAt} />
  if (route === undefined) return badge

  return (
    <figure className="courier-map">
      <CourierMap route={route} courier={position} live={live} />
      {badge}
      <figcaption>
        Trajet de démonstration,{' '}
        {/* Dans un autre onglet : quitter la page perdrait le jeton, et le suivi avec lui. */}
        <a href="https://www.openstreetmap.org/copyright" target="_blank" rel="noreferrer">
          {route.attribution}
        </a>
      </figcaption>
    </figure>
  )
}
