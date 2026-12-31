import { ROUTE_AREA, toMapPoint } from '../../../customer-web/src/delivery/lilleMap'
import type { Position } from '../api/contract'

// La carte du site, sans la recopier : son fond, son cadre et ses calculs. Si elle change dans le site, elle change ici.
export { default as lilleStreets } from '../../../customer-web/src/delivery/lille-streets.svg'
export { LILLE_MAP, ROUTE_AREA, toMapPoint, type MapPoint } from '../../../customer-web/src/delivery/lilleMap'
export { travelledPath } from '../../../customer-web/src/delivery/travelledPath'

/** Dans la partie que la carte montre toujours, sur ce téléphone comme sur l'écran du client. */
export function isOnMap(position: Position): boolean {
  const { x, y } = toMapPoint(position)
  const { centerX, centerY, width, height } = ROUTE_AREA
  return Math.abs(x - centerX) <= width / 2 && Math.abs(y - centerY) <= height / 2
}
