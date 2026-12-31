import { useCallback, useEffect, useMemo, useRef, useState, type ReactNode } from 'react'
import type { Mission } from '../api/contract'
import { GatewayError } from '../api/gateway'
import { accept, listAvailable, listMine } from '../api/missions'
import { usePositionSharing } from '../position/usePositionSharing'
import { failureMessage } from './failure'
import { MissionsContext, type MissionLists, type MissionsContextValue, type RefusedConfirmation } from './missionsContext'
import { pendingConfirmationsOf, type ConfirmationAction, type PendingConfirmation } from './pendingConfirmations'
import { usePendingConfirmations } from './usePendingConfirmations'

const REFRESH_INTERVAL_MS = 5_000

const STATUS_ONCE_RECORDED: Record<ConfirmationAction, Mission['status']> = {
  confirmPickup: 'PICKED_UP',
  confirmDelivery: 'DELIVERED',
}

/** Les listes après une action, sans attendre la prochaine lecture. */
function withUpdated({ available, inProgress }: MissionLists, updated: Mission): MissionLists {
  const others = (missions: readonly Mission[]) => missions.filter(({ id }) => id !== updated.id)
  const isFinished = updated.status === 'DELIVERED'
  return { available: others(available), inProgress: isFinished ? others(inProgress) : [...others(inProgress), updated] }
}

/** Les courses telles que le livreur les a laissées : avancées des étapes confirmées que Delivery n'a pas encore. */
function withPending(missions: readonly Mission[], pending: readonly PendingConfirmation[]): Mission[] {
  return missions.map((mission) => {
    const latest = pending.findLast(({ missionId }) => missionId === mission.id)
    return latest ? { ...mission, status: STATUS_ONCE_RECORDED[latest.action] } : mission
  })
}

/**
 * Les courses que Delivery ne montre plus, alors que l'appli attend encore sa réponse. Une remise a pu arriver sans que la
 * réponse revienne : la course reste à l'écran jusqu'au prochain envoi, qui dira si elle est enregistrée ou refusée.
 */
function missingWithoutAnswer(shown: readonly Mission[], read: readonly Mission[], pending: readonly PendingConfirmation[]) {
  const isMissing = ({ id }: Mission) => !read.some((mission) => mission.id === id)
  const isUnanswered = ({ id }: Mission) => pending.some(({ missionId }) => missionId === id)
  return shown.filter((mission) => isMissing(mission) && isUnanswered(mission))
}

interface MissionsProviderProps {
  courierId: string
  children: ReactNode
}

/** Les courses du livreur connecté, relues toutes les 5 secondes, et sa position, envoyée tant qu'une course est en cours. */
export function MissionsProvider({ courierId, children }: MissionsProviderProps) {
  const [knownLists, setKnownLists] = useState<MissionLists | null>(null)
  const [isOutdated, setIsOutdated] = useState(false)
  const [isNotCourier, setIsNotCourier] = useState(false)
  const [deliveredIds, setDeliveredIds] = useState<readonly string[]>([])
  const [refusals, setRefusals] = useState<readonly RefusedConfirmation[]>([])

  // Seule la dernière lecture compte : une réponse partie avant une action montrerait la course dans son état d'avant.
  const latestRead = useRef(0)
  const isReading = useRef(false)
  const refresh = useCallback(async () => {
    latestRead.current += 1
    const thisRead = latestRead.current
    const isSuperseded = () => thisRead !== latestRead.current
    isReading.current = true
    try {
      const [available, inProgress] = await Promise.all([listAvailable(), listMine()])
      if (isSuperseded()) return
      const pending = pendingConfirmationsOf(courierId)
      setKnownLists((current) => {
        const unanswered = missingWithoutAnswer(current?.inProgress ?? [], inProgress, pending)
        return { available, inProgress: [...inProgress, ...unanswered] }
      })
      setIsOutdated(false)
      setIsNotCourier(false)
    } catch (error) {
      if (isSuperseded()) return
      setIsOutdated(true)
      setIsNotCourier(error instanceof GatewayError && error.status === 403)
    } finally {
      if (!isSuperseded()) isReading.current = false
    }
  }, [courierId])

  useEffect(() => {
    // Appli cachée : personne ne regarde la liste. Elle est relue dès que l'appli revient devant.
    const refreshIfVisible = () => {
      if (!document.hidden) void refresh()
    }
    refreshIfVisible()
    // Une lecture lente finit avant la suivante : la remplacer toutes les 5 secondes ne laisserait jamais arriver sa réponse.
    const clock = setInterval(() => {
      if (!isReading.current) refreshIfVisible()
    }, REFRESH_INTERVAL_MS)
    document.addEventListener('visibilitychange', refreshIfVisible)
    return () => {
      clearInterval(clock)
      document.removeEventListener('visibilitychange', refreshIfVisible)
    }
  }, [refresh])

  const acceptMission = useCallback(
    async (missionId: string) => {
      try {
        const accepted = await accept(missionId)
        setKnownLists((current) => current && withUpdated(current, accepted))
      } finally {
        void refresh()
      }
    },
    [refresh],
  )

  const onRecorded = useCallback(
    (updated: Mission) => {
      setKnownLists((current) => current && withUpdated(current, updated))
      if (updated.status === 'DELIVERED') setDeliveredIds((current) => [...current, updated.id])
      void refresh()
    },
    [refresh],
  )
  const dismissRefusal = useCallback(
    (refusedId: string) => setRefusals((current) => current.filter(({ missionId }) => missionId !== refusedId)),
    [],
  )
  const onRefused = useCallback(
    ({ missionId, action }: PendingConfirmation, refusal: GatewayError) => {
      dismissRefusal(missionId)
      setRefusals((current) => [...current, { missionId, action, message: failureMessage(refusal) }])
      void refresh()
    },
    [dismissRefusal, refresh],
  )
  const { pending, waitingReason, confirm: keepAndSend } = usePendingConfirmations(courierId, { onRecorded, onRefused })
  const confirm = useCallback(
    (action: ConfirmationAction, missionId: string) => {
      dismissRefusal(missionId)
      keepAndSend(action, missionId)
    },
    [dismissRefusal, keepAndSend],
  )

  const lists = useMemo(
    () => knownLists && { ...knownLists, inProgress: withPending(knownLists.inProgress, pending) },
    [knownLists, pending],
  )

  const inProgress = knownLists?.inProgress
  const missionIds = useMemo(() => inProgress?.map(({ id }) => id) ?? [], [inProgress])
  const positionSharing = usePositionSharing(missionIds)

  const value = useMemo<MissionsContextValue>(
    () => ({
      lists,
      isOutdated,
      isNotCourier,
      deliveredIds,
      acceptMission,
      confirm,
      pending,
      waitingReason,
      refusals,
      dismissRefusal,
      positionSharing,
    }),
    [lists, isOutdated, isNotCourier, deliveredIds, acceptMission, confirm, pending, waitingReason, refusals, dismissRefusal, positionSharing],
  )
  return <MissionsContext.Provider value={value}>{children}</MissionsContext.Provider>
}
