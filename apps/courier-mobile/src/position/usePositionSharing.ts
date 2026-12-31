import { useCallback, useEffect, useRef, useState } from 'react'
import type { Position } from '../api/contract'
import { sendPosition } from '../api/missions'
import { SILENCE_LIMIT_MS, watchPhonePosition, type PhonePositionWatch, type PositionProblem } from './watchPhonePosition'

export interface PositionSharing {
  /** La dernière position du téléphone, ou null tant qu'il n'en donne pas. */
  position: Position | null
  problem: PositionProblem | null
  /** Vrai tant que Delivery reçoit les positions : le client voit le livreur. */
  isShared: boolean
  /** Redemande l'autorisation de lire la position. */
  askAgain: () => void
}

/** Envoie la position du téléphone à Delivery, pour chaque course en cours. Sans course en cours, le GPS est coupé. */
export function usePositionSharing(missionIds: readonly string[]): PositionSharing {
  const [position, setPosition] = useState<Position | null>(null)
  const [problem, setProblem] = useState<PositionProblem | null>(null)
  const [isShared, setIsShared] = useState(false)
  const phone = useRef<PhonePositionWatch | null>(null)
  const missionsToInform = useRef(missionIds)
  useEffect(() => {
    missionsToInform.current = missionIds
  }, [missionIds])

  const hasMission = missionIds.length > 0
  useEffect(() => {
    if (!hasMission) return
    let waiting: Position | null = null
    let sending = false
    let stopped = false
    let forgetSharing: ReturnType<typeof setTimeout> | undefined

    // Un envoi à la fois : si le réseau traîne, seule la position la plus récente attend son tour.
    const sendWaiting = async () => {
      if (sending) return
      sending = true
      while (waiting) {
        const latest = waiting
        waiting = null
        const results = await Promise.allSettled(missionsToInform.current.map((id) => sendPosition(id, latest)))
        const everyMissionInformed = results.every(({ status }) => status === 'fulfilled')
        if (everyMissionInformed && !stopped) {
          clearTimeout(forgetSharing)
          forgetSharing = setTimeout(() => setIsShared(false), SILENCE_LIMIT_MS)
          setIsShared(true)
        }
      }
      sending = false
    }

    phone.current = watchPhonePosition({
      onPosition: (latest) => {
        setPosition(latest)
        setProblem(null)
        waiting = latest
        void sendWaiting()
      },
      onProblem: (met) => {
        setPosition(null)
        setProblem(met)
      },
    })
    return () => {
      phone.current?.stop()
      stopped = true
      waiting = null
      clearTimeout(forgetSharing)
      setPosition(null)
      setProblem(null)
      setIsShared(false)
    }
  }, [hasMission])

  const askAgain = useCallback(() => phone.current?.askAgain(), [])
  return { position, problem, isShared, askAgain }
}
