import type { CSSProperties } from 'react'
import type { Position, Route } from '../api/deliveries'
import { Icon, type IconName } from '../components/Icon'
import { formatTime } from '../format'
import { useIsLive } from './freshness'
import { LILLE_MAP, ROUTE_AREA, toMapPoint, type MapPoint } from './lilleMap'
import lilleStreets from './lille-streets.svg'
import { travelledPath } from './travelledPath'

/** Ce dont styles.css a besoin pour cadrer la carte sur le trajet, à toutes les tailles d'écran. */
const FRAMING = {
  '--map-width': LILLE_MAP.width,
  '--map-height': LILLE_MAP.height,
  '--area-x': ROUTE_AREA.centerX,
  '--area-y': ROUTE_AREA.centerY,
  '--area-width': ROUTE_AREA.width,
  '--area-height': ROUTE_AREA.height,
} as CSSProperties

/** Mention demandée par la licence du fond de carte. Delivery donne celle du trajet. */
const STREETS_ATTRIBUTION = '© les contributeurs d’OpenStreetMap'

function describeMap(route: Route | undefined, courier: MapPoint | null): string {
  if (courier) return 'le livreur, entre le restaurant et l’adresse de livraison'
  return route ? 'le trajet, du restaurant à l’adresse de livraison' : 'le centre de Lille'
}

function Line({ className, points }: { className: string; points: readonly MapPoint[] }) {
  return <polyline className={className} points={points.map(({ x, y }) => `${x},${y}`).join(' ')} />
}

/** Un repère garde la même taille à l'écran quand la carte grandit : il est posé dessus, pas dessiné dedans. */
function Marker({ className, place, icon }: { className: string; place: MapPoint; icon: IconName }) {
  const position = { left: `${(place.x / LILLE_MAP.width) * 100}%`, top: `${(place.y / LILLE_MAP.height) * 100}%` }
  return (
    <span className={`marker ${className}`} style={position}>
      <Icon name={icon} />
    </span>
  )
}

/** Si la position du livreur est à jour (décision D-49 du livret). */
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

interface CourierMapProps {
  /** Absent tant que Delivery ne l'a pas donné : la carte montre alors les rues seules. */
  route: Route | undefined
  /** null tant que le livreur n'a pas envoyé de position : le trajet est alors en pointillés. */
  position: Position | null
}

/** Le livreur sur son trajet. Le fond est une image rangée dans le site : rien ne vient d'Internet (décision D-58). */
export function CourierMap({ route, position }: CourierMapProps) {
  const live = useIsLive(position?.recordedAt)
  const path = route?.path.map(toMapPoint) ?? []
  const courier = position && toMapPoint(position)
  return (
    <figure className="courier-map" style={FRAMING}>
      <div className="map-canvas">
        <svg viewBox={`0 0 ${LILLE_MAP.width} ${LILLE_MAP.height}`} role="img" aria-label={`Carte : ${describeMap(route, courier)}`}>
          <image href={lilleStreets} width={LILLE_MAP.width} height={LILLE_MAP.height} />
          <Line className={courier ? 'map-route map-route-ahead' : 'map-route map-route-waiting'} points={path} />
          {courier && <Line className="map-route" points={travelledPath(path, courier)} />}
        </svg>
        {route && <Marker className="map-start" place={toMapPoint(route.start)} icon="store" />}
        {route && <Marker className="map-destination" place={toMapPoint(route.destination)} icon="house" />}
        {courier && <Marker className={live ? 'map-courier map-courier-live' : 'map-courier'} place={courier} icon="motorbike" />}
      </div>
      {position && <FreshnessBadge live={live} recordedAt={position.recordedAt} />}
      <figcaption>
        Trajet de démonstration,{' '}
        {/* Dans un autre onglet : quitter la page perdrait le jeton, et le suivi avec lui. */}
        <a href="https://www.openstreetmap.org/copyright" target="_blank" rel="noreferrer">
          {route?.attribution ?? STREETS_ATTRIBUTION}
        </a>
      </figcaption>
    </figure>
  )
}
