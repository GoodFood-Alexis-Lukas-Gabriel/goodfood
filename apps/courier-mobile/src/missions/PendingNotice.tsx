import { Notice } from '../components/Notice'
import { useMissions } from './missionsContext'
import type { ConfirmationAction } from './pendingConfirmations'

const NOTED: Record<ConfirmationAction, string> = {
  confirmPickup: 'La récupération est notée',
  confirmDelivery: 'La livraison est notée',
}

/** Une étape confirmée qui n'a pas pu partir : le livreur n'a rien à refaire. Rien ne s'affiche tant que l'envoi suit son cours. */
export function PendingNotice({ missionId }: { missionId: string }) {
  const { pending, waitingReason } = useMissions()
  const latest = pending.findLast((confirmation) => confirmation.missionId === missionId)
  if (!latest || !waitingReason) return null
  const noted = NOTED[latest.action]
  return (
    <Notice icon="wifi-off">
      {waitingReason === 'noNetwork'
        ? `Pas de réseau. ${noted}, elle partira toute seule au retour.`
        : `GoodFood ne répond pas. ${noted}, elle partira toute seule.`}
    </Notice>
  )
}
