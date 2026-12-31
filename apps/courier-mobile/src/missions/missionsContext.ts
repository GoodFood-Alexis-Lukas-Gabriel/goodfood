import { createContext, useContext } from 'react'
import type { Mission } from '../api/contract'
import type { PositionSharing } from '../position/usePositionSharing'
import type { ConfirmationAction } from './pendingConfirmations'
import type { PendingConfirmations } from './usePendingConfirmations'

/** Les courses du livreur, et celles qu'il peut prendre. */
export interface MissionLists {
  /** Celles que n'importe quel livreur peut prendre. */
  available: readonly Mission[]
  /** Celles que ce livreur a acceptées, jusqu'à ce que Delivery ait enregistré leur remise. */
  inProgress: readonly Mission[]
}

/** Une étape que Delivery a refusée, parfois longtemps après l'appui : le livreur doit l'apprendre. */
export interface RefusedConfirmation {
  missionId: string
  action: ConfirmationAction
  message: string
}

export interface MissionsContextValue extends PendingConfirmations {
  /**
   * Ce que Delivery a donné en dernier, avancé des étapes confirmées qu'elle n'a pas encore : une course en cours est
   * « DELIVERED » quand sa remise attend d'être envoyée. null tant que Delivery n'a pas répondu une première fois.
   */
  lists: MissionLists | null
  /** La dernière lecture a échoué : les listes peuvent dater. */
  isOutdated: boolean
  /** Le compte connecté n'est pas celui d'un livreur : Delivery refuse de lui montrer les courses. */
  isNotCourier: boolean
  /** Les courses dont Delivery a enregistré la remise. Elle ne les donne plus : l'appli s'en souvient pour l'écran de fin. */
  deliveredIds: readonly string[]
  /** Échoue si Delivery refuse ou ne répond pas : rien n'est gardé pour plus tard. */
  acceptMission: (missionId: string) => Promise<void>
  /** Une par course au plus, la dernière. */
  refusals: readonly RefusedConfirmation[]
  dismissRefusal: (missionId: string) => void
  positionSharing: PositionSharing
}

export const MissionsContext = createContext<MissionsContextValue | null>(null)

export function useMissions(): MissionsContextValue {
  const value = useContext(MissionsContext)
  if (!value) {
    throw new Error('useMissions doit être appelé sous <MissionsProvider>.')
  }
  return value
}
