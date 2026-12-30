import { Link } from 'react-router'
import type { Order } from '../api/orders'
import { Icon } from '../components/Icon'
import { OrderDetails, OrderOrigin } from './OrderDetails'

/** Les fruits de GoodFood au bas de la page. Purement décoratifs : styles.css choisit l'image selon l'écran. */
function Fruits({ mood }: { mood: 'happy' | 'sad' }) {
  return (
    <div className="fruit-scene">
      <svg className="hills" viewBox="0 0 1280 260" preserveAspectRatio="none" aria-hidden="true">
        <path className="far-hill" d="M0 90C240 10 470 40 700 80C930 120 1100 40 1280 60V260H0Z" />
        <path className="near-hill" d="M0 170C260 100 520 130 760 150C980 168 1130 120 1280 140V260H0Z" />
      </svg>
      <div className={`fruits fruits-${mood}`} />
    </div>
  )
}

interface OrderEndingProps {
  order: Order
  message: string
}

export function DeliveredOrder({ order, message }: OrderEndingProps) {
  return (
    <div className="order-ending">
      <OrderOrigin order={order} />
      <h1>Bon appétit !</h1>
      <p className="lead">{message}</p>
      <OrderDetails order={order} />
      <Fruits mood="happy" />
    </div>
  )
}

export function CancelledOrder({ order, message }: OrderEndingProps) {
  return (
    <div className="order-ending">
      <section className="cancellation">
        <Icon name="circle-x" />
        <h1>{message}</h1>
        <p>Le paiement a été refusé, ou aucun livreur n’a pu la prendre.</p>
        <Link to="/" className="button primary">
          Commander à nouveau
        </Link>
      </section>
      <OrderOrigin order={order} />
      <OrderDetails order={order} />
      <Fruits mood="sad" />
    </div>
  )
}
