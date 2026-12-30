import type { Point, Route } from '../api/deliveries'
import { LILLE_MAP, toMapPoint } from './lilleMap'
import lilleStreets from './lille-streets.svg'

interface CourierMapProps {
  route: Route
  courier: Point
  live: boolean
}

/** Le livreur sur son trajet. Le fond est une image rangée dans le site : rien ne vient d'Internet (décision D-58). */
export function CourierMap({ route, courier, live }: CourierMapProps) {
  const { width, height } = LILLE_MAP
  const path = route.path.map(toMapPoint)
  const start = toMapPoint(route.start)
  const destination = toMapPoint(route.destination)
  const courierPlace = toMapPoint(courier)
  return (
    <svg viewBox={`0 0 ${width} ${height}`} role="img" aria-label="Carte : le livreur, entre le restaurant et l’adresse de livraison">
      <image href={lilleStreets} width={width} height={height} />
      <polyline className="map-route" points={path.map(({ x, y }) => `${x},${y}`).join(' ')} />
      <circle className="map-start" cx={start.x} cy={start.y} r="20" />
      {/* Une épingle, la pointe sur l'adresse de livraison. */}
      <path
        className="map-destination"
        transform={`translate(${destination.x} ${destination.y})`}
        d="M0 0C-14-34-44-58-44-92a44 44 0 1 1 88 0C44-58 14-34 0 0ZM-17-92a17 17 0 1 0 34 0a17 17 0 1 0-34 0Z"
      />
      <circle className={live ? 'map-courier map-courier-live' : 'map-courier'} cx={courierPlace.x} cy={courierPlace.y} r="30" />
    </svg>
  )
}
