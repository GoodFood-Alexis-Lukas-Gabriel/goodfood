import { Link } from 'react-router'
import { catalogApi } from '../api/catalog'
import { useApiData } from '../api/useApiData'
import { ErrorMessage } from '../components/ErrorMessage'
import { Loading } from '../components/Loading'

export function RestaurantsPage() {
  const { data: restaurants, error, loading, reload } = useApiData('restaurants', catalogApi.restaurants)

  return (
    <section>
      <h1>Restaurants</h1>
      {loading && <Loading label="Chargement des restaurants" />}
      {error !== undefined && <ErrorMessage error={error} onRetry={reload} />}
      {restaurants?.length === 0 && <p>Aucun restaurant ne livre pour l'instant.</p>}
      {restaurants && restaurants.length > 0 && (
        <ul className="restaurant-list">
          {restaurants.map((restaurant) => (
            <li key={restaurant.id} className="card">
              <h2>
                <Link to={`/restaurants/${restaurant.id}`}>{restaurant.name}</Link>
              </h2>
              <p>
                {restaurant.address}, {restaurant.city}
              </p>
            </li>
          ))}
        </ul>
      )}
    </section>
  )
}
