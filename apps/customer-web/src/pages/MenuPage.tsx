import { useState } from 'react'
import { Link, useParams } from 'react-router'
import { catalogApi, type MenuItem, type Restaurant } from '../api/catalog'
import { useApiData } from '../api/useApiData'
import { belongsToAnotherRestaurant } from '../cart/cart'
import { useCart } from '../cart/cartContext'
import { ErrorMessage } from '../components/ErrorMessage'
import { Loading } from '../components/Loading'
import { formatPrice } from '../format'

/** Les plats rangés par catégorie, dans l'ordre où Catalog les donne. */
function byCategory(menu: MenuItem[]): [string, MenuItem[]][] {
  const categories = new Map<string, MenuItem[]>()
  for (const item of menu) {
    categories.set(item.category, [...(categories.get(item.category) ?? []), item])
  }
  return [...categories]
}

async function loadRestaurantAndMenu(restaurantId: string, token: string) {
  const [restaurant, menu] = await Promise.all([
    catalogApi.restaurant(restaurantId, token),
    catalogApi.menu(restaurantId, token),
  ])
  return { restaurant, menu }
}

function MenuItemCard({ item, onAdd }: { item: MenuItem; onAdd: (item: MenuItem) => void }) {
  return (
    <li className="card menu-item">
      <div>
        <h3>{item.name}</h3>
        {item.description && <p>{item.description}</p>}
      </div>
      <div className="menu-item-actions">
        <span className="price">{formatPrice(item.price)}</span>
        {item.isAvailable ? (
          <button type="button" onClick={() => onAdd(item)} aria-label={`Ajouter ${item.name} au panier`}>
            Ajouter
          </button>
        ) : (
          <span className="unavailable">Indisponible</span>
        )}
      </div>
    </li>
  )
}

export function MenuPage() {
  const { restaurantId = '' } = useParams()
  const { cart, add } = useCart()
  const [lastAdded, setLastAdded] = useState<string>()
  const { data, error, loading, reload } = useApiData(`menu:${restaurantId}`, (token) =>
    loadRestaurantAndMenu(restaurantId, token),
  )

  const addToCart = (restaurant: Restaurant, item: MenuItem) => {
    const replacesCart = belongsToAnotherRestaurant(cart, restaurant.id)
    const confirmed =
      !replacesCart ||
      window.confirm(`Votre panier contient des plats de ${cart?.restaurantName}. Le vider pour commander chez ${restaurant.name} ?`)
    if (confirmed) {
      add({ id: restaurant.id, name: restaurant.name }, item)
      setLastAdded(`${item.name} ajouté au panier.`)
    }
  }

  if (loading) {
    return <Loading label="Chargement du menu" />
  }
  if (error !== undefined || !data) {
    return <ErrorMessage error={error} onRetry={reload} />
  }

  const { restaurant, menu } = data
  return (
    <section>
      <p>
        <Link to="/">← Tous les restaurants</Link>
      </p>
      <header className="restaurant-header">
        <h1>{restaurant.name}</h1>
        <p>
          {restaurant.address}, {restaurant.city}
        </p>
      </header>

      {/* Annonce l'ajout aux lecteurs d'écran, sans déplacer le focus. */}
      <p className="notice" role="status">
        {lastAdded}
        {lastAdded && (
          <>
            {' '}
            <Link to="/panier">Voir le panier</Link>
          </>
        )}
      </p>

      {menu.length === 0 && <p>Ce restaurant n'a pas encore de carte.</p>}
      {byCategory(menu).map(([category, items], index) => (
        <section key={category} aria-labelledby={`categorie-${index}`}>
          <h2 id={`categorie-${index}`}>{category}</h2>
          <ul className="menu-grid">
            {items.map((item) => (
              <MenuItemCard key={item.id} item={item} onAdd={(chosen) => addToCart(restaurant, chosen)} />
            ))}
          </ul>
        </section>
      ))}
    </section>
  )
}
