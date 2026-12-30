import type { Point } from '../api/deliveries'

/**
 * Le cadre du fond de carte lille-streets.svg : ses bords en degrés, sa taille en mètres. Il entoure le trajet de
 * démonstration, écrit dans Delivery (demo_route.py) : un trajet ailleurs demande un autre cadre, puis un autre fond
 * (scripts/draw-lille-streets.mjs, qui lit ces valeurs).
 */
export const LILLE_MAP = { west: 3.0501, east: 3.0735, north: 50.6404, south: 50.6284, width: 1652, height: 1336 }

/** La place d'un point sur le fond de carte, en mètres depuis son coin en haut à gauche. */
export function toMapPoint({ longitude, latitude }: Point): { x: number; y: number } {
  const { west, east, north, south, width, height } = LILLE_MAP
  return {
    x: Math.round(((longitude - west) / (east - west)) * width),
    y: Math.round(((north - latitude) / (north - south)) * height),
  }
}
