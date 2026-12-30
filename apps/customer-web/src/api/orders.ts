import type { components } from './generated/order'
import { apiRequest } from './http'

export type Order = components['schemas']['OrderResponse']
export type PlaceOrderRequest = components['schemas']['PlaceOrderRequest']
export type Address = components['schemas']['AddressDto']

/** Order, par la gateway, qui garde le chemin tel quel. */
export const ordersApi = {
  /**
   * Crée la commande. Renvoyer la même clé d'idempotence après une erreur ne crée pas de doublon :
   * Order rend la commande déjà créée.
   */
  place: (order: PlaceOrderRequest, idempotencyKey: string, token: string) =>
    apiRequest<Order>('/orders', {
      token,
      method: 'POST',
      body: order,
      headers: { 'Idempotency-Key': idempotencyKey },
    }),

  get: (orderId: string, token: string) => apiRequest<Order>(`/orders/${encodeURIComponent(orderId)}`, { token }),

  /** Les commandes de la personne, les plus récentes d'abord. */
  ofCustomer: (customerId: string, token: string) =>
    apiRequest<Order[]>(`/customers/${encodeURIComponent(customerId)}/orders`, { token }),
}
