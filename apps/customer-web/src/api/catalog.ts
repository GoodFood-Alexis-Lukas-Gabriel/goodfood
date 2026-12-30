import type { components } from './generated/catalog'
import { apiRequest } from './http'

export type Restaurant = components['schemas']['RestaurantResponse']
export type MenuItem = components['schemas']['MenuItemResponse']

/** Catalog, par la gateway : le préfixe /catalog y désigne le service. */
export const catalogApi = {
  restaurants: (token: string) => apiRequest<Restaurant[]>('/catalog/restaurants', { token }),

  restaurant: (restaurantId: string, token: string) =>
    apiRequest<Restaurant>(`/catalog/restaurants/${encodeURIComponent(restaurantId)}`, { token }),

  menu: (restaurantId: string, token: string) =>
    apiRequest<MenuItem[]>(`/catalog/restaurants/${encodeURIComponent(restaurantId)}/menu`, { token }),
}
