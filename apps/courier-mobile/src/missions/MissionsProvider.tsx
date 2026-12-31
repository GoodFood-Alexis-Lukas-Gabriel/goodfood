import { useCallback, useEffect, useMemo, useRef, useState, type ReactNode } from 'react'
import type { Mission } from '../api/contract'
import { GatewayError } from '../api/gateway'
import { accept, confirmDelivery, confirmPickup, listAvailable, listMine } from '../api/missions'
import { usePositionSharing } from '../position/usePositionSharing'
import { isRefusal } from './failure'
import { MissionsContext, type MissionAction, type MissionLists, type MissionsContextValue } from './missionsContext'

const REFRESH_INTERVAL_MS = 5_000

const SEND: Record<MissionAction, (missionId: string) => Promise<Mission>> = { accept, confirmPickup, confirmDelivery }

/** Les listes après une action, sans attendre la prochaine lecture. */
function withUpdated({ available, inProgress }: MissionLists, updated: Mission): MissionLists {
  const others = (missions: readonly Mission[]) => missions.filter(({ id }) => id !== updated.id)
  const isFinished = updated.status === 'DELIVERED'
  return { available: others(available), inProgress: isFinished ? others(inProgress) : [...others(inProgress), updated] }
}

/** Les courses du livreur connecté, relues toutes les 5 secondes, et sa position, envoyée tant qu'une course est en cours. */
export function MissionsProvider({ children }: { children: ReactNode }) {
  const [lists, setLists] = useState<MissionLists | null>(null)
  const [isOutdated, setIsOutdated] = useState(false)
  const [isNotCourier, setIsNotCourier] = useState(false)
  const [deliveredId, setDeliveredId] = useState<string | null>(null)
  // Une remise partie sans que sa réponse revienne : si la course quitte ensuite celles du livreur, Delivery l'a reçue.
  const unansweredDeliveryId = useRef<string | null>(null)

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
      setLists({ available, inProgress })
      setIsOutdated(false)
      setIsNotCourier(false)
      const unansweredId = unansweredDeliveryId.current
      if (unansweredId && !inProgress.some(({ id }) => id === unansweredId)) {
        setDeliveredId(unansweredId)
        unansweredDeliveryId.current = null
      }
    } catch (error) {
      if (isSuperseded()) return
      setIsOutdated(true)
      setIsNotCourier(error instanceof GatewayError && error.status === 403)
    } finally {
      if (!isSuperseded()) isReading.current = false
    }
  }, [])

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

  const perform = useCallback(
    async (action: MissionAction, missionId: string) => {
      try {
        const updated = await SEND[action](missionId)
        setLists((current) => current && withUpdated(current, updated))
        if (updated.status === 'DELIVERED') setDeliveredId(missionId)
      } catch (error) {
        if (action === 'confirmDelivery' && !isRefusal(error)) unansweredDeliveryId.current = missionId
        throw error
      } finally {
        void refresh()
      }
    },
    [refresh],
  )
  const forgetDelivered = useCallback(() => setDeliveredId(null), [])

  const inProgress = lists?.inProgress
  const missionIds = useMemo(() => inProgress?.map(({ id }) => id) ?? [], [inProgress])
  const positionSharing = usePositionSharing(missionIds)

  const value = useMemo<MissionsContextValue>(
    () => ({ lists, isOutdated, isNotCourier, deliveredId, forgetDelivered, perform, positionSharing }),
    [lists, isOutdated, isNotCourier, deliveredId, forgetDelivered, perform, positionSharing],
  )
  return <MissionsContext.Provider value={value}>{children}</MissionsContext.Provider>
}
