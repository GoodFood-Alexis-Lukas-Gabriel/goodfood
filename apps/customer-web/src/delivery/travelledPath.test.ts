import { describe, expect, it } from 'vitest'
import { travelledPath } from './travelledPath'

const restaurant = { x: 0, y: 0 }
const corner = { x: 100, y: 0 }
const home = { x: 100, y: 50 }
const path = [restaurant, corner, home]

describe('travelledPath', () => {
  it.each([
    ['au restaurant', restaurant, [restaurant, restaurant]],
    ['à côté de la rue', { x: 40, y: 3 }, [restaurant, { x: 40, y: 0 }]],
    ['après le virage', { x: 100, y: 20 }, [restaurant, corner, { x: 100, y: 20 }]],
    ['au-delà de l’arrivée', { x: 100, y: 80 }, [restaurant, corner, home]],
  ])('s’arrête au point du trajet le plus proche du livreur : %s', (_, courier, travelled) => {
    expect(travelledPath(path, courier)).toEqual(travelled)
  })

  it('accepte deux points du trajet au même endroit', () => {
    expect(travelledPath([restaurant, restaurant, corner], { x: 60, y: 0 })).toEqual([restaurant, restaurant, { x: 60, y: 0 }])
  })

  it('ne trace rien tant que le trajet est inconnu', () => {
    expect(travelledPath([], restaurant)).toEqual([])
  })
})
