import { expect, it } from 'vitest'
import { LILLE_MAP, ROUTE_AREA, toMapPoint } from './lilleMap'

const { west, east, north, south, width, height } = LILLE_MAP

it('place le nord-ouest en haut à gauche de la carte, et le sud-est en bas à droite', () => {
  expect(toMapPoint({ longitude: west, latitude: north })).toEqual({ x: 0, y: 0 })
  expect(toMapPoint({ longitude: east, latitude: south })).toEqual({ x: width, y: height })
})

it('garde la partie à montrer à l’intérieur de la carte', () => {
  const { centerX, centerY, width: areaWidth, height: areaHeight } = ROUTE_AREA

  expect(centerX - areaWidth / 2).toBeGreaterThanOrEqual(0)
  expect(centerX + areaWidth / 2).toBeLessThanOrEqual(width)
  expect(centerY - areaHeight / 2).toBeGreaterThanOrEqual(0)
  expect(centerY + areaHeight / 2).toBeLessThanOrEqual(height)
})
