import { Link } from 'react-router'
import { ordersApi } from '../api/orders'
import { useApiData } from '../api/useApiData'
import { useCustomer } from '../auth/authContext'
import { ErrorMessage } from '../components/ErrorMessage'
import { Loading } from '../components/Loading'
import { formatDateTime, formatPrice } from '../format'
import { statusLabel } from '../orders/orderStatus'

/** Les commandes de la personne : elle y retrouve celle à suivre, même après avoir fermé l'onglet. */
export function OrdersPage() {
  const { id: customerId } = useCustomer()
  const { data: orders, error, loading, reload } = useApiData(`orders:${customerId}`, (token) =>
    ordersApi.ofCustomer(customerId, token),
  )

  return (
    <section>
      <h1>Mes commandes</h1>
      {loading && <Loading label="Chargement des commandes" />}
      {error !== undefined && <ErrorMessage error={error} onRetry={reload} />}
      {orders?.length === 0 && (
        <p>
          Aucune commande pour l'instant. <Link to="/">Choisir un restaurant</Link>
        </p>
      )}
      {orders && orders.length > 0 && (
        <ul className="order-list">
          {orders.map((order) => (
            <li key={order.id} className="card">
              <Link to={`/commandes/${order.id}`}>
                {order.restaurantName}, le {formatDateTime(order.createdAt)}
              </Link>
              <span>{formatPrice(order.totalAmount)}</span>
              <span className="badge-status">{statusLabel(order.status)}</span>
            </li>
          ))}
        </ul>
      )}
    </section>
  )
}
