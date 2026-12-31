import { useCallback, useEffect, useState } from 'react'
import type { Mission } from '../api/contract'
import { GatewayError } from '../api/gateway'
import { confirmDelivery, confirmPickup } from '../api/missions'
import { isRefusal } from './failure'
import {
  dropConfirmation,
  keepConfirmation,
  pendingConfirmationsOf,
  type ConfirmationAction,
  type PendingConfirmation,
} from './pendingConfirmations'

const RETRY_DELAY_MS = 5_000

const SEND: Record<ConfirmationAction, (missionId: string) => Promise<Mission>> = { confirmPickup, confirmDelivery }

interface DeliveryAnswers {
  onRecorded: (updated: Mission) => void
  onRefused: (confirmation: PendingConfirmation, refusal: GatewayError) => void
}

/** Pourquoi le dernier envoi reste à refaire : personne n'a répondu, ou GoodFood a répondu qu'il est en panne. */
export type WaitingReason = 'noNetwork' | 'outage'

export interface PendingConfirmations {
  /** Les étapes confirmées dont Delivery n'a pas encore répondu, la plus ancienne d'abord. */
  pending: readonly PendingConfirmation[]
  /** null tant que l'envoi suit son cours. Après un échec, il repart au bout de 5 secondes. */
  waitingReason: WaitingReason | null
  confirm: (action: ConfirmationAction, missionId: string) => void
}

/**
 * Garde chaque étape confirmée dans le téléphone, et l'envoie jusqu'à ce que Delivery réponde. Une seule part à la fois, la
 * plus ancienne : une remise n'arrive jamais avant sa récupération. En renvoyer une que Delivery a déjà ne change rien.
 */
export function usePendingConfirmations(courierId: string, { onRecorded, onRefused }: DeliveryAnswers): PendingConfirmations {
  const [pending, setPending] = useState<readonly PendingConfirmation[]>(() => pendingConfirmationsOf(courierId))
  const [waitingReason, setWaitingReason] = useState<WaitingReason | null>(null)

  const oldest = pending.at(0)
  useEffect(() => {
    if (!oldest) return
    let isStopped = false
    let retry: ReturnType<typeof setTimeout> | undefined

    const forgetOldest = () => {
      dropConfirmation(oldest)
      setPending((current) => current.filter((confirmation) => confirmation !== oldest))
      setWaitingReason(null)
    }
    const send = async () => {
      try {
        const updated = await SEND[oldest.action](oldest.missionId)
        if (isStopped) return
        forgetOldest()
        onRecorded(updated)
      } catch (error) {
        // Le livreur n'est plus connecté : l'étape reste dans le téléphone et repartira à son retour. Ce refus-ci ne compte
        // pas : si un autre livreur s'est connecté entre-temps, l'appel a été rejoué avec son jeton.
        if (isStopped) return
        if (isRefusal(error)) {
          forgetOldest()
          onRefused(oldest, error)
        } else {
          setWaitingReason(error instanceof GatewayError ? 'outage' : 'noNetwork')
          retry = setTimeout(send, RETRY_DELAY_MS)
        }
      }
    }
    void send()
    return () => {
      isStopped = true
      clearTimeout(retry)
    }
  }, [oldest, onRecorded, onRefused])

  const confirm = useCallback(
    (action: ConfirmationAction, missionId: string) => {
      const confirmation = { courierId, missionId, action }
      keepConfirmation(confirmation)
      setPending((current) => [...current, confirmation])
    },
    [courierId],
  )
  return { pending, waitingReason, confirm }
}
