import type { Mission } from '../api/contract'
import { BackHeader } from '../components/BackHeader'
import { RouteMap } from '../map/RouteMap'
import { PositionNotice } from '../position/PositionNotice'
import { MissionButton } from './MissionButton'
import { MissionPlace } from './MissionPlace'
import { useMissions } from './missionsContext'
import { MissionSteps } from './MissionSteps'
import { PendingNotice } from './PendingNotice'
import { useRoute } from './useRoute'

interface MissionInProgressProps {
  mission: Mission
  /** Pourquoi Delivery a refusé la dernière étape confirmée. */
  refusal?: string
}

/** Une course acceptée : le livreur et son trajet sur la carte, où aller, et l'étape à confirmer. */
export function MissionInProgress({ mission, refusal }: MissionInProgressProps) {
  const { confirm, waitingReason, positionSharing } = useMissions()
  const route = useRoute(mission.id)
  const isPickedUp = mission.status !== 'ACCEPTED'
  // Une course en cours n'est « livrée » que pour le livreur : sa confirmation n'a pas encore reçu de réponse.
  const isHandedOver = mission.status === 'DELIVERED'
  const handoverProgress = waitingReason ? 'Livraison en attente d’envoi' : 'Envoi…'
  // L'appli annonce une position envoyée pendant 20 secondes encore : à côté de « Pas de réseau », ce serait faux.
  const sharing = { ...positionSharing, isShared: positionSharing.isShared && !waitingReason }
  return (
    <>
      <BackHeader title={isPickedUp ? 'Livrez la commande' : 'Allez au restaurant'} />
      <main className="in-progress">
        <div className="map-area">
          <RouteMap route={route} position={sharing.position} isPickedUp={isPickedUp} />
          {sharing.isShared && <p className="shared">Position envoyée</p>}
        </div>
        <section className="sheet" aria-label="La course">
          <PendingNotice missionId={mission.id} />
          <PositionNotice sharing={sharing} />
          <MissionSteps status={mission.status} />
          {isPickedUp ? (
            <MissionPlace icon="house" name="Adresse de livraison" address={mission.deliveryAddress} />
          ) : (
            <MissionPlace icon="store" name={mission.restaurantName} address={mission.pickupAddress} />
          )}
          {isPickedUp ? (
            <MissionButton
              label="Commande livrée"
              onPress={() => confirm('confirmDelivery', mission.id)}
              busyLabel={isHandedOver && handoverProgress}
              failure={refusal}
            />
          ) : (
            <MissionButton label="Commande récupérée" onPress={() => confirm('confirmPickup', mission.id)} failure={refusal} />
          )}
        </section>
      </main>
    </>
  )
}
