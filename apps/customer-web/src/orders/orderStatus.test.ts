import { describe, expect, it } from 'vitest'
import { ORDER_STATUSES, isFinal, statusLabel, stepIndex } from './orderStatus'

describe('orderStatus', () => {
  it('donne un libellé en français à chaque statut, et le code tel quel à un statut inconnu', () => {
    for (const status of ORDER_STATUSES) {
      expect(statusLabel(status)).not.toBe(status)
    }
    expect(statusLabel('REFUNDED')).toBe('REFUNDED')
  })

  it('reconnaît une commande qui ne changera plus', () => {
    expect(isFinal('DELIVERED')).toBe(true)
    expect(isFinal('CANCELLED')).toBe(true)
    expect(isFinal('IN_DELIVERY')).toBe(false)
  })

  it("place chaque statut du parcours dans l'ordre, et met une annulation hors du parcours", () => {
    expect(stepIndex('PENDING_PAYMENT')).toBe(0)
    expect(stepIndex('DELIVERED')).toBe(4)
    expect(stepIndex('CANCELLED')).toBe(-1)
  })
})
