import { useState } from 'react'
import { failureMessage, isRefusal } from './failure'
import { useMissions } from './missionsContext'

/** Pourquoi la course n'a pas été prise. */
export interface AcceptanceFailure {
  message: string
  /** La réponse est non. Sinon, l'appli n'a pas eu de réponse, et la course a pu être prise quand même. */
  isRefused: boolean
}

export interface Acceptance {
  accept: () => Promise<void>
  /** La demande attend sa réponse : le bouton ne répond pas d'ici là. */
  isBusy: boolean
  /** L'échec de la dernière demande, ou null. */
  failure: AcceptanceFailure | null
}

/** Prendre cette course. Sans réponse, le livreur doit réessayer : un autre a pu la prendre entre-temps. */
export function useAcceptance(missionId: string): Acceptance {
  const { acceptMission } = useMissions()
  const [isBusy, setIsBusy] = useState(false)
  const [failure, setFailure] = useState<AcceptanceFailure | null>(null)

  const accept = async () => {
    setIsBusy(true)
    setFailure(null)
    try {
      await acceptMission(missionId)
    } catch (error) {
      setFailure({ message: failureMessage(error), isRefused: isRefusal(error) })
    } finally {
      setIsBusy(false)
    }
  }
  return { accept, isBusy, failure }
}
