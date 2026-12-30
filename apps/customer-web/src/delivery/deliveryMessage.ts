import type { MissionStatus } from '../api/deliveries'
import type { OrderStatus } from '../orders/orderStatus'

/** Les étapes de la livraison, dans l'ordre, avec les statuts qui y correspondent chez Order et chez Delivery. */
const STAGES: readonly { statuses: readonly (OrderStatus | MissionStatus)[]; message: string }[] = [
  { statuses: ['DELIVERY_PENDING', 'AVAILABLE'], message: 'Votre commande attend un livreur.' },
  { statuses: ['ACCEPTED'], message: 'Un livreur va chercher votre commande au restaurant.' },
  { statuses: ['IN_DELIVERY', 'PICKED_UP', 'IN_TRANSIT'], message: 'Un livreur apporte votre commande.' },
  { statuses: ['DELIVERED'], message: 'Votre commande a été livrée. Bon appétit !' },
]

function stageOf(status: string | undefined): number {
  return STAGES.findIndex((stage) => stage.statuses.some((stageStatus) => stageStatus === status))
}

/**
 * Où en est la livraison, d'après le plus avancé des deux services. Order apprend chaque étape après Delivery ; mais quand
 * le suivi de Delivery est coupé, c'est son dernier statut connu qui retarde.
 */
export function deliveryMessage(orderStatus: string, missionStatus: MissionStatus | undefined): string | undefined {
  const reachedStage = Math.max(stageOf(orderStatus), stageOf(missionStatus))
  return STAGES[reachedStage]?.message
}
