import { describe, expect, it } from 'vitest'
import type { MissionStatus } from '../api/deliveries'
import { progressMessage } from './orderProgress'

const WAITING = 'Votre commande attend un livreur.'
const FETCHING = 'Un livreur va chercher votre commande au restaurant.'
const COMING = 'Un livreur apporte votre commande.'
const DELIVERED = 'Votre commande a été livrée.'

describe('progressMessage', () => {
  it.each<[string, MissionStatus | undefined, string]>([
    ['PENDING_PAYMENT', undefined, 'Votre paiement est en cours.'],
    ['PAID', undefined, 'Votre paiement est accepté.'],
    ['DELIVERY_PENDING', undefined, WAITING],
    ['DELIVERY_PENDING', 'AVAILABLE', WAITING],
    ['DELIVERY_PENDING', 'ACCEPTED', FETCHING],
    ['IN_DELIVERY', 'PICKED_UP', COMING],
    ['IN_DELIVERY', 'IN_TRANSIT', COMING],
    ['DELIVERED', 'DELIVERED', DELIVERED],
  ])('Order %s, Delivery %s : « %s »', (orderStatus, missionStatus, message) => {
    expect(progressMessage(orderStatus, missionStatus)).toBe(message)
  })

  it.each<[string, MissionStatus, string]>([
    ['DELIVERY_PENDING', 'PICKED_UP', COMING],
    ['IN_DELIVERY', 'DELIVERED', DELIVERED],
  ])('suit Delivery quand Order retarde (%s, %s)', (orderStatus, missionStatus, message) => {
    expect(progressMessage(orderStatus, missionStatus)).toBe(message)
  })

  it('suit Order quand le suivi de Delivery est resté en arrière', () => {
    expect(progressMessage('DELIVERED', 'ACCEPTED')).toBe(DELIVERED)
  })

  it('dit une commande annulée, même si un livreur l’avait déjà acceptée', () => {
    expect(progressMessage('CANCELLED', 'ACCEPTED')).toBe('Votre commande a été annulée')
  })

  it.each<[MissionStatus | undefined]>([[undefined], ['PICKED_UP']])('montre tel quel un statut inconnu d’Order (Delivery : %s)', (missionStatus) => {
    expect(progressMessage('REFUNDED', missionStatus)).toBe('REFUNDED')
  })
})
