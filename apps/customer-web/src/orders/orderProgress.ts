import type { MissionStatus } from '../api/deliveries'
import { statusLabel, type OrderStatus } from './orderStatus'

/** Les étapes d'une commande, dans l'ordre, avec les statuts qui y correspondent chez Order et chez Delivery. */
const STAGES: readonly { statuses: readonly (OrderStatus | MissionStatus)[]; message: string }[] = [
  { statuses: ['PENDING_PAYMENT'], message: 'Votre paiement est en cours.' },
  { statuses: ['PAID'], message: 'Votre paiement est accepté.' },
  { statuses: ['DELIVERY_PENDING', 'AVAILABLE'], message: 'Votre commande attend un livreur.' },
  { statuses: ['ACCEPTED'], message: 'Un livreur va chercher votre commande au restaurant.' },
  { statuses: ['IN_DELIVERY', 'PICKED_UP', 'IN_TRANSIT'], message: 'Un livreur apporte votre commande.' },
  { statuses: ['DELIVERED'], message: 'Votre commande a été livrée.' },
  { statuses: ['CANCELLED'], message: 'Votre commande a été annulée' },
]

function stageOf(status: string | undefined): number {
  return STAGES.findIndex((stage) => stage.statuses.some((stageStatus) => stageStatus === status))
}

/**
 * Où en est la commande, en une phrase, d'après le plus avancé des deux services. Order apprend chaque étape après Delivery ;
 * mais quand le suivi de Delivery est coupé, c'est son dernier statut connu qui retarde.
 */
export function progressMessage(orderStatus: string, missionStatus: MissionStatus | undefined): string {
  const orderStage = stageOf(orderStatus)
  const orderStatusIsUnknown = orderStage === -1
  if (orderStatusIsUnknown) return statusLabel(orderStatus)
  return STAGES[Math.max(orderStage, stageOf(missionStatus))].message
}
