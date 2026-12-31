import type { Mission, Route } from '../api/contract'
import { json, problem, type Reply } from './goodfood'

const MISSIONS = '/delivery/deliveries'
export const AVAILABLE = `GET ${MISSIONS}/available`
export const MINE = `GET ${MISSIONS}/mine`
export const actionOn = (missionId: string, step: 'accept' | 'pickup' | 'complete' | 'positions') =>
  `POST ${MISSIONS}/${missionId}/${step}`
export const routeOf = (missionId: string) => `GET ${MISSIONS}/${missionId}/route`

const INSTRUCTIONS = '2ᵉ étage, digicode 45A'

export function mission(id: string, status: Mission['status'] = 'AVAILABLE', street = '8 rue des Stations'): Mission {
  return {
    id,
    orderId: `commande-${id}`,
    status,
    restaurantName: 'GoodFood Lille Centre',
    pickupAddress: { street: '12 rue Faidherbe', city: 'Lille' },
    deliveryAddress: { street, postalCode: '59000', city: 'Lille', instructions: status === 'AVAILABLE' ? undefined : INSTRUCTIONS },
  }
}

const start = { longitude: 3.0695, latitude: 50.6366 }
const destination = { longitude: 3.0533, latitude: 50.6314 }
export const route: Route = { start, destination, path: [start, destination], attribution: '© OpenStreetMap' }

/** Delivery, avec ces courses : elle les fait avancer, comme la vraie, et ne montre plus une course livrée. */
export function fakeDelivery(missions: Mission[]) {
  const listWhere = (isListed: (mission: Mission) => boolean): Reply => () => Response.json(missions.filter(isListed))
  const advance = (id: string, status: Mission['status']): Reply => () => {
    const index = missions.findIndex((candidate) => candidate.id === id)
    missions[index] = mission(id, status, missions[index].deliveryAddress.street)
    return Response.json(missions[index])
  }
  const routes: Record<string, Reply> = {
    [AVAILABLE]: listWhere(({ status }) => status === 'AVAILABLE'),
    [MINE]: listWhere(({ status }) => status !== 'AVAILABLE' && status !== 'DELIVERED'),
  }
  for (const { id } of missions) {
    routes[actionOn(id, 'accept')] = advance(id, 'ACCEPTED')
    routes[actionOn(id, 'pickup')] = advance(id, 'PICKED_UP')
    routes[actionOn(id, 'complete')] = advance(id, 'DELIVERED')
    routes[actionOn(id, 'positions')] = () => new Response(null, { status: 204 })
    routes[routeOf(id)] = json(route)
  }
  return routes
}

export const alreadyAccepted = problem(409, 'ALREADY_ACCEPTED')
