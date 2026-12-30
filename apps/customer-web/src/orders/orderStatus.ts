import type { IconName } from '../components/Icon'

/**
 * Statuts d'une commande, tels qu'Order les écrit (OrderStatusCodes, côté service). Le contrat
 * OpenAPI ne les liste pas encore : ils sont recopiés ici (dette DL-57 du livret).
 */
export const ORDER_STATUSES = ['PENDING_PAYMENT', 'PAID', 'DELIVERY_PENDING', 'IN_DELIVERY', 'DELIVERED', 'CANCELLED'] as const
export type OrderStatus = (typeof ORDER_STATUSES)[number]

/** Les étapes d'une commande qui se passe bien, dans l'ordre. */
export const ORDER_STEPS: readonly { status: OrderStatus; label: string; icon: IconName }[] = [
  { status: 'PENDING_PAYMENT', label: 'Commande reçue', icon: 'receipt-text' },
  { status: 'PAID', label: 'Paiement accepté', icon: 'credit-card' },
  { status: 'DELIVERY_PENDING', label: 'En attente du livreur', icon: 'clock' },
  { status: 'IN_DELIVERY', label: 'En route', icon: 'motorbike' },
  { status: 'DELIVERED', label: 'Livrée', icon: 'house' },
]

const LABELS: Record<OrderStatus, string> = {
  PENDING_PAYMENT: 'Paiement en cours',
  PAID: 'Paiement accepté',
  DELIVERY_PENDING: 'En attente du livreur',
  IN_DELIVERY: 'En route vers vous',
  DELIVERED: 'Livrée',
  CANCELLED: 'Annulée',
}

function isKnownStatus(status: string): status is OrderStatus {
  return (ORDER_STATUSES as readonly string[]).includes(status)
}

export function statusLabel(status: string): string {
  return isKnownStatus(status) ? LABELS[status] : status
}

/** Une commande livrée ou annulée ne change plus : inutile de la relire. */
export function isFinal(status: string): boolean {
  return status === 'DELIVERED' || status === 'CANCELLED'
}

/** Delivery a une mission pour cette commande : Order attend de le savoir pour écrire DELIVERY_PENDING. */
export function hasMission(status: string): boolean {
  return status === 'DELIVERY_PENDING' || status === 'IN_DELIVERY'
}

/** Rang de l'étape atteinte dans ORDER_STEPS, ou -1 pour un statut hors du parcours (annulée, inconnu). */
export function stepIndex(status: string): number {
  return ORDER_STEPS.findIndex((step) => step.status === status)
}
