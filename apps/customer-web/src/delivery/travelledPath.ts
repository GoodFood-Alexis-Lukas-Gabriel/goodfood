import type { MapPoint } from './lilleMap'

/** Le point d'un tronçon le plus proche du livreur. */
function nearestOnLeg(start: MapPoint, end: MapPoint, courier: MapPoint): MapPoint {
  const [legX, legY] = [end.x - start.x, end.y - start.y]
  const squaredLength = legX ** 2 + legY ** 2
  if (squaredLength === 0) return start
  const share = ((courier.x - start.x) * legX + (courier.y - start.y) * legY) / squaredLength
  const shareOnLeg = Math.min(1, Math.max(0, share))
  return { x: start.x + shareOnLeg * legX, y: start.y + shareOnLeg * legY }
}

/** La partie du trajet déjà faite : du restaurant au point du trajet le plus proche du livreur. */
export function travelledPath(path: readonly MapPoint[], courier: MapPoint): MapPoint[] {
  let travelled: MapPoint[] = []
  let shortestDistance = Infinity
  for (let leg = 1; leg < path.length; leg += 1) {
    const nearest = nearestOnLeg(path[leg - 1], path[leg], courier)
    const distance = Math.hypot(courier.x - nearest.x, courier.y - nearest.y)
    if (distance < shortestDistance) {
      shortestDistance = distance
      travelled = [...path.slice(0, leg), nearest]
    }
  }
  return travelled
}
