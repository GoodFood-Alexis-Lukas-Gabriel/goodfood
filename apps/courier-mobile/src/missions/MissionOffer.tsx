import type { Mission } from '../api/contract'
import { BackHeader } from '../components/BackHeader'
import { MissionButton } from './MissionButton'
import { MissionPlace } from './MissionPlace'
import type { MissionActionState } from './useMissionAction'

/** Une course que personne n'a prise : où aller, et le bouton pour l'accepter. */
export function MissionOffer({ mission, state }: { mission: Mission; state: MissionActionState }) {
  return (
    <>
      <BackHeader title="Course" />
      <main className="page">
        <div className="card places">
          <MissionPlace icon="store" name={mission.restaurantName} address={mission.pickupAddress} />
          <MissionPlace icon="house" name="Adresse de livraison" address={mission.deliveryAddress} />
        </div>
        <p className="hint">L’étage et le digicode s’affichent une fois la course acceptée.</p>
      </main>
      <footer className="bottom">
        <MissionButton action="accept" label="Accepter la course" state={state} />
      </footer>
    </>
  )
}
