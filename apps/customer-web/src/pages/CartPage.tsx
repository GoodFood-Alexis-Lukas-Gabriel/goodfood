import { Link } from 'react-router'
import { cartTotal, isEmpty, lineTotal, type CartLine } from '../cart/cart'
import { useCart } from '../cart/cartContext'
import { formatPrice } from '../format'

function CartLineRow({ line }: { line: CartLine }) {
  const { changeQuantity } = useCart()
  return (
    <li className="card cart-line">
      <div>
        <h2>{line.name}</h2>
        <p>{formatPrice(line.unitPrice)} l'unité</p>
      </div>
      <div className="quantity" role="group" aria-label={`Quantité de ${line.name}`}>
        <button type="button" onClick={() => changeQuantity(line.menuItemId, line.quantity - 1)} aria-label={`Retirer un ${line.name}`}>
          −
        </button>
        <output aria-live="polite">{line.quantity}</output>
        <button type="button" onClick={() => changeQuantity(line.menuItemId, line.quantity + 1)} aria-label={`Ajouter un ${line.name}`}>
          +
        </button>
      </div>
      <span className="price">{formatPrice(lineTotal(line))}</span>
      <button type="button" className="link-button" onClick={() => changeQuantity(line.menuItemId, 0)}>
        {/* L'espace reste hors du span : dedans, le nom lu par un lecteur d'écran devient « SupprimerGarlic Bread ». */}
        Supprimer <span className="visually-hidden">{line.name}</span>
      </button>
    </li>
  )
}

export function CartPage() {
  const { cart } = useCart()

  if (isEmpty(cart)) {
    return (
      <section>
        <h1>Panier</h1>
        <p>Votre panier est vide.</p>
        <Link to="/">Choisir un restaurant</Link>
      </section>
    )
  }

  return (
    <section className="two-columns">
      <div>
        <h1>Panier</h1>
        <p>
          Chez <Link to={`/restaurants/${cart.restaurantId}`}>{cart.restaurantName}</Link>
        </p>
        <ul className="cart-lines">
          {cart.lines.map((line) => (
            <CartLineRow key={line.menuItemId} line={line} />
          ))}
        </ul>
      </div>
      <aside className="card summary" aria-label="Total du panier">
        <p className="total">
          <span>Total</span>
          <strong>{formatPrice(cartTotal(cart))}</strong>
        </p>
        <Link to="/commande" className="button primary">
          Valider le panier
        </Link>
      </aside>
    </section>
  )
}
