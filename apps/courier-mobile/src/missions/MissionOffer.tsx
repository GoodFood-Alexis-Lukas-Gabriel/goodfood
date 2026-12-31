import type { Mission } from '../api/contract'
import { BackHeader } from '../components/BackHeader'
import { MissionButton } from './MissionButton'
import { MissionPlace } from './MissionPlace'
import type { Acceptance } from './useAcceptance'

interface MissionOfferProps {
  mission: Mission
  acceptance: Acceptance
}

/** Une course que personne n'a prise : où aller, et le bouton pour l'accepter. */
export function MissionOffer({ mission, acceptance: { accept, isBusy, failure } }: MissionOfferProps) {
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
        <MissionButton label="Accepter la course" onPress={accept} busyLabel={isBusy && 'Envoi…'} failure={failure?.message} />
      </footer>
    </>
  )
}
