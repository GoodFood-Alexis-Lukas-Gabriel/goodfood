import type { Mission, Position, Route } from './contract'
import { get, post } from './gateway'

const MISSIONS = '/delivery/deliveries'

/** Les courses que n'importe quel livreur peut prendre, sans les indications du client. */
export const listAvailable = () => get<Mission[]>(`${MISSIONS}/available`)

/** Les courses que ce livreur a acceptées et pas encore livrées. */
export const listMine = () => get<Mission[]>(`${MISSIONS}/mine`)

// Refaire une de ces trois actions ne change rien : Delivery rend la même mission, sans prévenir le client deux fois.
export const accept = (missionId: string) => post<Mission>(`${MISSIONS}/${missionId}/accept`)
export const confirmPickup = (missionId: string) => post<Mission>(`${MISSIONS}/${missionId}/pickup`)
export const confirmDelivery = (missionId: string) => post<Mission>(`${MISSIONS}/${missionId}/complete`)

export const sendPosition = (missionId: string, position: Position) =>
  post<void>(`${MISSIONS}/${missionId}/positions`, position)

/** Le trajet à dessiner. Delivery ne le donne qu'au livreur qui a accepté la course. */
export const readRoute = (missionId: string) => get<Route>(`${MISSIONS}/${missionId}/route`)
