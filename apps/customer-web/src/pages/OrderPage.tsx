import { useParams } from 'react-router'
import type { Order } from '../api/orders'
import { ErrorMessage } from '../components/ErrorMessage'
import { Loading } from '../components/Loading'
import { useCourierTracking } from '../delivery/useCourierTracking'
import { CancelledOrder, DeliveredOrder } from '../orders/OrderEnding'
import { OrderInProgress } from '../orders/OrderInProgress'
import { progressMessage } from '../orders/orderProgress'
import { hasMission } from '../orders/orderStatus'
import { useOrderTracking } from '../orders/useOrderTracking'

function TrackedOrder({ order, refreshFailed }: { order: Order; refreshFailed: boolean }) {
  const { missionStatus, position, route } = useCourierTracking(order.id, hasMission(order.status))
  const message = progressMessage(order.status, missionStatus)
  const cancelled = order.status === 'CANCELLED'
  // Delivery le sait avant Order.
  const delivered = order.status === 'DELIVERED' || missionStatus === 'DELIVERED'
  const inProgress = !cancelled && !delivered
  return (
    <>
      {/* Pour un lecteur d'écran : toujours là, alors que le titre change de place, il annonce chaque étape. */}
      <p className="visually-hidden" role="status">
        {message}
      </p>
      {inProgress && <OrderInProgress order={order} message={message} route={route} position={position} refreshFailed={refreshFailed} />}
      {cancelled && <CancelledOrder order={order} message={message} />}
      {!cancelled && delivered && <DeliveredOrder order={order} message={message} />}
    </>
  )
}

export function OrderPage() {
  const { orderId = '' } = useParams()
  const { order, error } = useOrderTracking(orderId)

  if (!order) {
    return error === undefined ? <Loading label="Chargement de la commande" /> : <ErrorMessage error={error} />
  }
  return <TrackedOrder key={order.id} order={order} refreshFailed={error !== undefined} />
}
