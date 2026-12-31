import type { Position, Route } from '../api/contract'
import { IconDrawing, type IconName } from '../components/Icon'
import { isOnMap, LILLE_MAP, lilleStreets, ROUTE_AREA, toMapPoint, travelledPath, type MapPoint } from './lilleMap'

/** Le cadre : tout le trajet de démonstration, quelle que soit la taille du téléphone. */
const VISIBLE_AREA = [
  ROUTE_AREA.centerX - ROUTE_AREA.width / 2,
  ROUTE_AREA.centerY - ROUTE_AREA.height / 2,
  ROUTE_AREA.width,
  ROUTE_AREA.height,
].join(' ')

/** Mention demandée par la licence du fond de carte. Delivery donne celle du trajet. */
const STREETS_ATTRIBUTION = '© les contributeurs d’OpenStreetMap'

function Line({ className, points }: { className: string; points: readonly MapPoint[] }) {
  return <polyline className={className} points={points.map(({ x, y }) => `${x},${y}`).join(' ')} />
}

/** Un repère rond. Son dessin, de 24 unités, est agrandi à 112 mètres : la carte se mesure en mètres. */
function Marker({ className, place, radius, icon }: { className: string; place: MapPoint; radius: number; icon: IconName }) {
  return (
    <g className={`marker ${className}`} transform={`translate(${place.x} ${place.y})`}>
      <circle r={radius} />
      <g className="marker-icon" transform="translate(-56 -56) scale(4.67)">
        <IconDrawing name={icon} />
      </g>
    </g>
  )
}

interface RouteMapProps {
  /** Absent tant que Delivery ne l'a pas donné : la carte montre alors les rues seules. */
  route: Route | undefined
  /** null tant que le téléphone n'a pas donné sa position. */
  position: Position | null
  /** Le livreur a la commande : la partie du trajet déjà faite est plus foncée. */
  isPickedUp: boolean
}

/** Le livreur et son trajet, sur la carte du site : rangée dans l'appli, elle ne demande rien à Internet. */
export function RouteMap({ route, position, isPickedUp }: RouteMapProps) {
  const path = route?.path.map(toMapPoint) ?? []
  const courier = position && isOnMap(position) ? toMapPoint(position) : null
  const isOnTheWay = isPickedUp && courier !== null
  return (
    <figure className="route-map">
      <svg viewBox={VISIBLE_AREA} role="img" aria-label={courier ? 'Carte : vous et votre trajet' : 'Carte : votre trajet'}>
        <image href={lilleStreets} width={LILLE_MAP.width} height={LILLE_MAP.height} />
        <Line className={isOnTheWay ? 'route route-ahead' : 'route route-waiting'} points={path} />
        {isOnTheWay && <Line className="route" points={travelledPath(path, courier)} />}
        {route && <Marker className="marker-start" place={toMapPoint(route.start)} radius={75} icon="store" />}
        {route && <Marker className="marker-destination" place={toMapPoint(route.destination)} radius={75} icon="house" />}
        {courier && <Marker className="marker-courier" place={courier} radius={98} icon="motorbike" />}
      </svg>
      <figcaption>
        Trajet de démonstration,{' '}
        <a href="https://www.openstreetmap.org/copyright" target="_blank" rel="noreferrer">
          {route?.attribution ?? STREETS_ATTRIBUTION}
        </a>
      </figcaption>
    </figure>
  )
}
