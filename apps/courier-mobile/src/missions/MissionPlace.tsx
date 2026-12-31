import type { Address } from '../api/contract'
import { Icon } from '../components/Icon'
import { fullAddress } from './address'

interface MissionPlaceProps {
  icon: 'store' | 'house'
  name: string
  address: Address
}

/** Un endroit où aller : le restaurant ou le client, avec ses indications quand Delivery les donne. */
export function MissionPlace({ icon, name, address }: MissionPlaceProps) {
  return (
    <div className="place">
      <span className="place-icon">
        <Icon name={icon} />
      </span>
      <div>
        <h2>{name}</h2>
        <p>{fullAddress(address)}</p>
        {address.instructions && <p className="instructions">{address.instructions}</p>}
      </div>
    </div>
  )
}
