import { createContext, useContext } from 'react'
import type { Mission } from '../api/contract'
import type { PositionSharing } from '../position/usePositionSharing'

/** Les courses, telles que Delivery les a données en dernier. */
export interface MissionLists {
  /** Celles que n'importe quel livreur peut prendre. */
  available: readonly Mission[]
  /** Celles que ce livreur a acceptées et pas encore livrées. */
  inProgress: readonly Mission[]
}

/** Ce que le livreur fait d'une course. */
export type MissionAction = 'accept' | 'confirmPickup' | 'confirmDelivery'

export interface MissionsContextValue {
  /** null tant que Delivery n'a pas répondu une première fois. */
  lists: MissionLists | null
  /** La dernière lecture a échoué : les listes peuvent dater. */
  isOutdated: boolean
  /** Le compte connecté n'est pas celui d'un livreur : Delivery refuse de lui montrer les courses. */
  isNotCourier: boolean
  /** La course qui vient d'être livrée. Delivery ne la donne plus : l'appli la retient jusqu'à forgetDelivered. */
  deliveredId: string | null
  forgetDelivered: () => void
  perform: (action: MissionAction, missionId: string) => Promise<void>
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
