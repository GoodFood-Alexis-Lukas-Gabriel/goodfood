import type { Point } from '../api/deliveries'

/**
 * Le cadre du fond de carte lille-streets.svg : ses bords en degrés, sa taille en mètres. Il entoure le trajet de
 * démonstration, écrit dans Delivery (demo_route.py) : un trajet ailleurs demande un autre cadre, puis un autre fond
 * (scripts/draw-lille-streets.mjs, qui lit ces valeurs).
 */
export const LILLE_MAP = { west: 3.033, east: 3.084, north: 50.6424, south: 50.6264, width: 3600, height: 1781 }

/**
 * La partie de la carte à garder visible, en mètres : le trajet de démonstration et ses repères. La carte déborde
 * davantage à gauche, sous le panneau de la commande.
 */
export const ROUTE_AREA = { centerX: 2033, centerY: 880, width: 1600, height: 1300 }

export interface MapPoint {
  x: number
  y: number
}

/** La place d'un point sur le fond de carte, en mètres depuis son coin en haut à gauche. */
export function toMapPoint({ longitude, latitude }: Point): MapPoint {
  const { west, east, north, south, width, height } = LILLE_MAP
  return {
    x: Math.round(((longitude - west) / (east - west)) * width),
    y: Math.round(((north - latitude) / (north - south)) * height),
  }
}
