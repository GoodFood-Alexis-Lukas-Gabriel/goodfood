import { describe, expect, it } from 'vitest'
import type { MissionStatus } from '../api/deliveries'
import { deliveryMessage } from './deliveryMessage'

const WAITING = 'Votre commande attend un livreur.'
const FETCHING = 'Un livreur va chercher votre commande au restaurant.'
const COMING = 'Un livreur apporte votre commande.'
const DELIVERED = 'Votre commande a été livrée. Bon appétit !'

describe('deliveryMessage', () => {
  it.each<[string, MissionStatus | undefined, string]>([
    ['DELIVERY_PENDING', undefined, WAITING],
    ['DELIVERY_PENDING', 'AVAILABLE', WAITING],
    ['DELIVERY_PENDING', 'ACCEPTED', FETCHING],
    ['IN_DELIVERY', 'PICKED_UP', COMING],
    ['IN_DELIVERY', 'IN_TRANSIT', COMING],
    ['DELIVERED', 'DELIVERED', DELIVERED],
  ])('Order %s, Delivery %s : « %s »', (orderStatus, missionStatus, message) => {
    expect(deliveryMessage(orderStatus, missionStatus)).toBe(message)
  })

  it.each<[string, MissionStatus, string]>([
    ['DELIVERY_PENDING', 'PICKED_UP', COMING],
    ['IN_DELIVERY', 'DELIVERED', DELIVERED],
  ])('suit Delivery quand Order retarde (%s, %s)', (orderStatus, missionStatus, message) => {
    expect(deliveryMessage(orderStatus, missionStatus)).toBe(message)
  })

  it('suit Order quand le suivi de Delivery est resté en arrière', () => {
    expect(deliveryMessage('DELIVERED', 'ACCEPTED')).toBe(DELIVERED)
  })

  it('ne dit rien tant que la livraison n’a pas commencé', () => {
    expect(deliveryMessage('PAID', undefined)).toBeUndefined()
  })
})
