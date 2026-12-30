import { useEffect, useState, type SubmitEvent } from 'react'
import { Link, Navigate } from 'react-router'
import { ApiError } from '../api/http'
import { ordersApi, type Address } from '../api/orders'
import { useCustomer } from '../auth/authContext'
import { cartTotal, isEmpty, lineTotal, type Cart } from '../cart/cart'
import { useCart } from '../cart/cartContext'
import { ErrorMessage } from '../components/ErrorMessage'
import { formatPrice } from '../format'
// Le contrat de l'adresse fait foi : pays livrés et longueurs se lisent ici, sans copie.
import addressContract from '../../../../apis/events/address.v1.schema.json'

const addressRules = addressContract.properties
const countryNames = new Intl.DisplayNames(['fr'], { type: 'region' })

const DEFAULT_COUNTRY = addressRules.country.enum[0]
const EMPTY_ADDRESS: Address = { street: '', postalCode: '', city: '', country: DEFAULT_COUNTRY, instructions: '' }

function orderRequest(cart: Cart, address: Address) {
  return {
    restaurantId: cart.restaurantId,
    items: cart.lines.map((line) => ({ menuItemId: line.menuItemId, quantity: line.quantity })),
    // Order refuse la commande (422) si les prix ont changé depuis l'ajout au panier.
    expectedTotal: cartTotal(cart),
    deliveryAddress: { ...address, instructions: address.instructions?.trim() || null },
  }
}

function Recap({ cart }: { cart: Cart }) {
  return (
    <section className="card summary" aria-labelledby="recapitulatif">
      <h2 id="recapitulatif">Récapitulatif</h2>
      <p>Chez {cart.restaurantName}</p>
      <ul className="recap-lines">
        {cart.lines.map((line) => (
          <li key={line.menuItemId}>
            <span>
              {line.quantity} × {line.name}
            </span>
            <span>{formatPrice(lineTotal(line))}</span>
          </li>
        ))}
      </ul>
      <p className="total">
        <span>Total</span>
        <strong>{formatPrice(cartTotal(cart))}</strong>
      </p>
      <Link to="/panier">Modifier le panier</Link>
    </section>
  )
}

/** Le premier envoi avait abouti sans que sa réponse arrive, et le panier ou l'adresse a changé depuis. */
function AlreadyPlaced({ orderId }: { orderId: string }) {
  return (
    <section>
      <h1>Votre commande était déjà enregistrée</h1>
      <p role="alert">Votre premier envoi était bien arrivé : la commande garde les plats et l'adresse de cet envoi.</p>
      <Link to={`/commandes/${orderId}`}>Suivre la commande</Link>
    </section>
  )
}

export function CheckoutPage() {
  const { accessToken } = useCustomer()
  const { cart, clear } = useCart()
  const [address, setAddress] = useState<Address>(EMPTY_ADDRESS)
  const [submitting, setSubmitting] = useState(false)
  const [failure, setFailure] = useState<unknown>()
  const [placedOrderId, setPlacedOrderId] = useState<string>()
  const [existingOrderId, setExistingOrderId] = useState<string>()
  const cartIsOrdered = placedOrderId !== undefined || existingOrderId !== undefined

  // Dans un effet, pour ne vider le panier que si cette page est encore affichée. La cliente partie pendant l'envoi garde
  // son panier et sa clé : le renvoyer la mène à sa commande, sans en créer une autre.
  useEffect(() => {
    if (cartIsOrdered) {
      clear()
    }
  }, [cartIsOrdered, clear])

  // Testés avant le panier : une fois la commande créée, le panier vide ne doit pas renvoyer au panier.
  if (placedOrderId) {
    return <Navigate to={`/commandes/${placedOrderId}`} replace />
  }
  if (existingOrderId) {
    return <AlreadyPlaced orderId={existingOrderId} />
  }
  if (isEmpty(cart)) {
    return <Navigate to="/panier" replace />
  }

  const update = (field: keyof Address) => (event: { target: { value: string } }) =>
    setAddress((current) => ({ ...current, [field]: event.target.value }))

  const placeOrder = async (event: SubmitEvent<HTMLFormElement>) => {
    event.preventDefault()
    setSubmitting(true)
    setFailure(undefined)
    try {
      const order = await ordersApi.place(orderRequest(cart, address), cart.orderKey, accessToken)
      setPlacedOrderId(order.id)
    } catch (error) {
      const alreadyPlacedOrderId = error instanceof ApiError ? error.orderId : undefined
      if (alreadyPlacedOrderId) {
        setExistingOrderId(alreadyPlacedOrderId)
      } else {
        setFailure(error)
        setSubmitting(false)
      }
    }
  }

  return (
    <div className="two-columns">
      <form className="card" onSubmit={placeOrder} aria-labelledby="livraison">
        <h1 id="livraison">Adresse de livraison</h1>
        <label>
          Rue et numéro
          <input
            value={address.street ?? ''}
            onChange={update('street')}
            autoComplete="street-address"
            maxLength={addressRules.street.maxLength}
            required
          />
        </label>
        <div className="field-row">
          <label>
            Code postal
            <input
              value={address.postalCode ?? ''}
              onChange={update('postalCode')}
              autoComplete="postal-code"
              minLength={addressRules.postalCode.minLength}
              maxLength={addressRules.postalCode.maxLength}
              required
            />
          </label>
          <label>
            Ville
            <input
              value={address.city ?? ''}
              onChange={update('city')}
              autoComplete="address-level2"
              maxLength={addressRules.city.maxLength}
              required
            />
          </label>
        </div>
        <label>
          Pays
          <select value={address.country ?? DEFAULT_COUNTRY} onChange={update('country')} autoComplete="country">
            {addressRules.country.enum.map((code) => (
              <option key={code} value={code}>
                {countryNames.of(code)}
              </option>
            ))}
          </select>
        </label>
        <label>
          Instructions pour le livreur (facultatif)
          <textarea
            value={address.instructions ?? ''}
            onChange={update('instructions')}
            maxLength={addressRules.instructions.maxLength}
            rows={2}
          />
        </label>

        {failure !== undefined && <ErrorMessage error={failure} />}

        <button type="submit" className="primary" disabled={submitting}>
          {submitting ? 'Envoi de la commande…' : `Commander pour ${formatPrice(cartTotal(cart))}`}
        </button>
      </form>
      <Recap cart={cart} />
    </div>
  )
}
