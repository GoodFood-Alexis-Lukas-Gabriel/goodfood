import { useState } from 'react'
import type { Position, Route } from '../api/deliveries'
import type { Order } from '../api/orders'
import { CourierMap } from '../delivery/CourierMap'
import { OrderDetails, OrderOrigin } from './OrderDetails'
import { OrderSteps } from './OrderSteps'

/** La place de déplier le détail à côté de la carte. Même largeur que dans styles.css, qui ne peut pas la lire ici. */
const WIDE_SCREEN = '(width >= 1000px)'

interface OrderInProgressProps {
  order: Order
  message: string
  route: Route | undefined
  position: Position | null
  refreshFailed: boolean
}

/** La commande en cours : la carte sur toute la page, et un panneau qui dit où elle en est. */
export function OrderInProgress({ order, message, route, position, refreshFailed }: OrderInProgressProps) {
  const [startsOnWideScreen] = useState(() => window.matchMedia(WIDE_SCREEN).matches)
  return (
    <div className="order-in-progress">
      <CourierMap route={route} position={position} />
      <section className="order-panel" aria-label="Votre commande">
        <OrderOrigin order={order} />
        <h1>{message}</h1>
        <OrderSteps status={order.status} />
        {refreshFailed && <p className="notice">La mise à jour du statut a échoué ; nouvel essai dans quelques secondes.</p>}
        <OrderDetails order={order} openAtFirst={startsOnWideScreen} />
      </section>
    </div>
  )
}
