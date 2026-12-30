import { readEventData } from './eventStream'
import type { components } from './generated/delivery'
import { apiRequest, callGateway } from './http'

export type Tracking = components['schemas']['Tracking']
export type MissionStatus = Tracking['status']
export type Position = components['schemas']['Position']
export type Point = components['schemas']['Point']
export type Route = components['schemas']['Route']

const trackingPath = (orderId: string) => `/delivery/deliveries/by-order/${encodeURIComponent(orderId)}`

/** Delivery, par la gateway, sous le préfixe /delivery. */
export const deliveriesApi = {
  /** Où en est la livraison d'une commande, et la dernière position du livreur. */
  tracking: (orderId: string, token: string, signal: AbortSignal) =>
    apiRequest<Tracking>(trackingPath(orderId), { token, signal }),

  /** Le même suivi, rendu à chaque changement. S'arrête quand Delivery ferme le flux : livraison faite, ou jeton expiré. */
  async *follow(orderId: string, token: string, signal: AbortSignal): AsyncGenerator<Tracking> {
    const headers = { Accept: 'text/event-stream' }
    const { body } = await callGateway(`${trackingPath(orderId)}/stream`, { token, signal, headers })
    if (body === null) return
    for await (const data of readEventData(body)) {
      yield JSON.parse(data) as Tracking
    }
  },

  route: (deliveryId: string, token: string, signal: AbortSignal) =>
    apiRequest<Route>(`/delivery/deliveries/${encodeURIComponent(deliveryId)}/route`, { token, signal }),
}
