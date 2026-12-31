import { Notice } from '../components/Notice'
import { useMissions } from './missionsContext'
import type { ConfirmationAction } from './pendingConfirmations'

const NOT_RECORDED: Record<ConfirmationAction, string> = {
  confirmPickup: 'Votre récupération n’a pas été enregistrée.',
  confirmDelivery: 'Votre livraison n’a pas été enregistrée.',
}

/** Une étape gardée sans réseau peut être refusée plus tard, quand le livreur a quitté la course : la liste le dit aussi. */
export function RefusalNotices() {
  const { refusals, dismissRefusal } = useMissions()
  return refusals.map(({ missionId, action, message }) => (
    <Notice key={missionId} icon="circle-x" action={{ label: 'OK', onClick: () => dismissRefusal(missionId) }}>
      {NOT_RECORDED[action]} {message}
    </Notice>
  ))
}
