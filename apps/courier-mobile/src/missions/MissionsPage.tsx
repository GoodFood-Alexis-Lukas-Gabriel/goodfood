import { Link } from 'react-router'
import type { Mission } from '../api/contract'
import { Icon } from '../components/Icon'
import { Loading } from '../components/Loading'
import { logo } from '../components/pictures'
import { ProfileMenu } from '../components/ProfileMenu'
import { shortAddress } from './address'
import { useMissions } from './missionsContext'
import { OutdatedNotice } from './OutdatedNotice'
import { RefusalNotices } from './RefusalNotices'

/** Ce qu'il reste à faire d'une course en cours. Livrée, elle attend encore la réponse de Delivery. */
const NEXT_STEP: Partial<Record<Mission['status'], string>> = {
  ACCEPTED: 'À récupérer',
  PICKED_UP: 'À livrer',
  IN_TRANSIT: 'À livrer',
  DELIVERED: 'En attente d’envoi',
}

function MissionCard({ mission, nextStep }: { mission: Mission; nextStep?: string }) {
  return (
    <li>
      <Link to={`/courses/${mission.id}`} className="card mission-card">
        <div>
          {nextStep && <span className="tag">{nextStep}</span>}
          <h3>{mission.restaurantName}</h3>
          <p>
            <Icon name="store" />
            {shortAddress(mission.pickupAddress)}
          </p>
          <p>
            <Icon name="house" />
            {shortAddress(mission.deliveryAddress)}
          </p>
        </div>
        <Icon name="chevron-right" />
      </Link>
    </li>
  )
}

/** L'accueil : les courses du livreur, puis celles qu'il peut prendre. */
export function MissionsPage() {
  const { lists, isOutdated } = useMissions()
  return (
    <>
      <header className="home-header">
        <h1>
          <img src={logo} alt="GoodFood Livreur" width="106" height="42" />
        </h1>
        <ProfileMenu />
      </header>
      <main className="page">
        <RefusalNotices />
        {isOutdated && <OutdatedNotice />}
        {!lists && !isOutdated && <Loading label="Chargement des courses" />}
        {lists && lists.inProgress.length > 0 && (
          <section>
            <h2>En cours</h2>
            <ul className="missions">
              {lists.inProgress.map((mission) => (
                <MissionCard key={mission.id} mission={mission} nextStep={NEXT_STEP[mission.status]} />
              ))}
            </ul>
          </section>
        )}
        {lists && (
          <section>
            <h2>
              À prendre <span className="count">{lists.available.length}</span>
            </h2>
            {lists.available.length === 0 && <p>Aucune course pour l’instant. La liste se met à jour toute seule.</p>}
            <ul className="missions">
              {lists.available.map((mission) => (
                <MissionCard key={mission.id} mission={mission} />
              ))}
            </ul>
          </section>
        )}
      </main>
    </>
  )
}
