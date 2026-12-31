import { useState } from 'react'
import { failureMessage, isRefusal } from './failure'
import { useMissions, type MissionAction } from './missionsContext'

/** Pourquoi une action n'a pas abouti. */
export interface ActionFailure {
  action: MissionAction
  message: string
  /** Delivery a répondu non. Sinon, personne n'a répondu, et l'action a pu passer quand même. */
  isRefused: boolean
}

export interface MissionActionState {
  run: (action: MissionAction) => Promise<void>
  /** Une action attend sa réponse : aucun bouton ne répond d'ici là. */
  isBusy: boolean
  /** L'échec de la dernière action, ou null. */
  failure: ActionFailure | null
}

/** Ce que le livreur fait de cette course, une action à la fois. */
export function useMissionAction(missionId: string): MissionActionState {
  const { perform } = useMissions()
  const [isBusy, setIsBusy] = useState(false)
  const [failure, setFailure] = useState<ActionFailure | null>(null)

  const run = async (action: MissionAction) => {
    setIsBusy(true)
    setFailure(null)
    try {
      await perform(action, missionId)
    } catch (error) {
      setFailure({ action, message: failureMessage(error), isRefused: isRefusal(error) })
    } finally {
      setIsBusy(false)
    }
  }
  return { run, isBusy, failure }
}
