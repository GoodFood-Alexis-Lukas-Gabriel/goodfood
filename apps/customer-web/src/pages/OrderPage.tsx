import { Link, useParams } from 'react-router'
import type { Address, Order } from '../api/orders'
import { ErrorMessage } from '../components/ErrorMessage'
import { Loading } from '../components/Loading'
import { CourierPosition } from '../delivery/CourierPosition'
import { deliveryMessage } from '../delivery/deliveryMessage'
import { useCourierTracking } from '../delivery/useCourierTracking'
import { formatDateTime, formatPrice } from '../format'
import { ORDER_STEPS, hasMission, isFinal, statusLabel, stepIndex } from '../orders/orderStatus'
import { useOrderTracking } from '../orders/useOrderTracking'

/** Les étapes de la commande, celle en cours mise en avant (maquette 07-order-tracking). */
function StatusSteps({ status }: { status: string }) {
  const reached = stepIndex(status)
  return (
    <ol className="steps" aria-label="Avancement de la commande">
      {ORDER_STEPS.map((step, index) => {
        const state = index < reached ? 'done' : index === reached ? 'current' : 'todo'
        return (
          <li key={step.status} className={`step step-${state}`} aria-current={state === 'current' ? 'step' : undefined}>
            {step.label}
          </li>
        )
      })}
    </ol>
  )
}

/** La livraison : où elle en est, et le livreur sur la carte dès qu'il envoie sa position. */
function DeliveryStatus({ order }: { order: Order }) {
  const { missionStatus, position, route } = useCourierTracking(order.id, hasMission(order.status))
  const message = deliveryMessage(order.status, missionStatus)
  return (
    <>
      {/* Lu aussi par un lecteur d'écran : à l'acceptation de la mission, seule cette phrase change. */}
      <div aria-live="polite">{message !== undefined && <p className="delivery">{message}</p>}</div>
      {position !== null && <CourierPosition position={position} route={route} />}
    </>
  )
}

function formatAddress(address: Address): string {
  return [address.street, `${address.postalCode} ${address.city}`, address.country].join(', ')
}

function OrderDetails({ order }: { order: Order }) {
  return (
    <section className="card summary" aria-labelledby="detail">
      <h2 id="detail">Détail</h2>
      <ul className="recap-lines">
        {order.items.map((item) => (
          <li key={item.menuItemId}>
            <span>
              {item.quantity} × {item.productName}
            </span>
            <span>{formatPrice(item.lineTotal)}</span>
          </li>
        ))}
      </ul>
      <p className="total">
        <span>Total</span>
        <strong>{formatPrice(order.totalAmount)}</strong>
      </p>
      <p>Livraison : {formatAddress(order.deliveryAddress)}</p>
    </section>
  )
}

export function OrderPage() {
  const { orderId = '' } = useParams()
  const { order, error } = useOrderTracking(orderId)

  if (!order) {
    return error === undefined ? <Loading label="Chargement de la commande" /> : <ErrorMessage error={error} />
  }

  const cancelled = order.status === 'CANCELLED'
  return (
    <div className="two-columns">
      <section>
        <h1>Commande chez {order.restaurantName}</h1>
        <p>Passée le {formatDateTime(order.createdAt)}</p>

        {/* Un lecteur d'écran annonce chaque changement de statut. */}
        <p className="status" role="status">
          Statut : <strong>{statusLabel(order.status)}</strong>
        </p>

        {cancelled ? (
          <div className="error">
            <p>Votre commande a été annulée : le paiement a été refusé, ou aucun livreur n'a pu la prendre.</p>
            <Link to="/">Commander à nouveau</Link>
          </div>
        ) : (
          <>
            <StatusSteps status={order.status} />
            <DeliveryStatus key={order.id} order={order} />
          </>
        )}

        {error !== undefined && !isFinal(order.status) && (
          <p className="notice">La mise à jour du statut a échoué ; nouvel essai dans quelques secondes.</p>
        )}
      </section>
      <OrderDetails order={order} />
    </div>
  )
}
