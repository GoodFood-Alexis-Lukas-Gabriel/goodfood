import type { Mission } from '../api/contract'
import { BackHeader } from '../components/BackHeader'
import { RouteMap } from '../map/RouteMap'
import { PositionNotice } from '../position/PositionNotice'
import { MissionButton } from './MissionButton'
import { MissionPlace } from './MissionPlace'
import { useMissions } from './missionsContext'
import { MissionSteps } from './MissionSteps'
import type { MissionActionState } from './useMissionAction'
import { useRoute } from './useRoute'

/** Une course acceptée : le livreur et son trajet sur la carte, où aller, et l'étape à confirmer. */
export function MissionInProgress({ mission, state }: { mission: Mission; state: MissionActionState }) {
  const { positionSharing } = useMissions()
  const route = useRoute(mission.id)
  const isPickedUp = mission.status !== 'ACCEPTED'
  return (
    <>
      <BackHeader title={isPickedUp ? 'Livrez la commande' : 'Allez au restaurant'} />
      <main className="in-progress">
        <div className="map-area">
          <RouteMap route={route} position={positionSharing.position} isPickedUp={isPickedUp} />
          {positionSharing.isShared && <p className="shared">Position envoyée</p>}
        </div>
        <section className="sheet" aria-label="La course">
          <PositionNotice sharing={positionSharing} />
          <MissionSteps status={mission.status} />
          {isPickedUp ? (
            <MissionPlace icon="house" name="Adresse de livraison" address={mission.deliveryAddress} />
          ) : (
            <MissionPlace icon="store" name={mission.restaurantName} address={mission.pickupAddress} />
          )}
          {isPickedUp ? (
            <MissionButton action="confirmDelivery" label="Commande livrée" state={state} />
          ) : (
            <MissionButton action="confirmPickup" label="Commande récupérée" state={state} />
          )}
        </section>
      </main>
    </>
  )
}
