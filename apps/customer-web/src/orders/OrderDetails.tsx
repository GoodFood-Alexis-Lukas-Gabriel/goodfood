import type { Address, Order } from '../api/orders'
import { Icon } from '../components/Icon'
import { formatDateTime, formatItemCount, formatPrice } from '../format'

function formatAddress(address: Address): string {
  return [address.street, `${address.postalCode} ${address.city}`, address.country].join(', ')
}

/** De quelle commande il s'agit. */
export function OrderOrigin({ order }: { order: Order }) {
  return (
    <p className="order-origin">
      <strong>{order.restaurantName}</strong>
      <br />
      Passée le {formatDateTime(order.createdAt)}
    </p>
  )
}

/** Le détail de la commande, qui se replie sur une ligne : le nombre d'articles et le total. */
export function OrderDetails({ order, openAtFirst = false }: { order: Order; openAtFirst?: boolean }) {
  const itemCount = order.items.reduce((count, item) => count + item.quantity, 0)
  return (
    <details className="order-details" open={openAtFirst}>
      <summary>
        <span>{formatItemCount(itemCount)}</span>
        <strong>{formatPrice(order.totalAmount)}</strong>
        <Icon name="chevron-down" />
      </summary>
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
      <p className="delivery-address">
        <Icon name="map-pin" />
        <span>
          <span className="visually-hidden">Livraison : </span>
          {formatAddress(order.deliveryAddress)}
        </span>
      </p>
    </details>
  )
}
