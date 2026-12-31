/**
 * Ce que le livreur confirme sur place, parfois sans réseau. Accepter une course n'en fait pas partie : sans réponse de
 * Delivery, un autre livreur a pu la prendre.
 */
export type ConfirmationAction = 'confirmPickup' | 'confirmDelivery'

/** Une étape que le livreur a confirmée, et dont Delivery n'a pas encore répondu. */
export interface PendingConfirmation {
  courierId: string
  missionId: string
  action: ConfirmationAction
}

/** Gardé dans le téléphone : ni une coupure, ni une reconnexion, ni un arrêt de l'appli ne perdent une étape confirmée. */
const STORAGE_KEY = 'pendingConfirmations'

function readAll(): PendingConfirmation[] {
  return JSON.parse(localStorage.getItem(STORAGE_KEY) ?? '[]')
}

function writeAll(confirmations: PendingConfirmation[]): void {
  localStorage.setItem(STORAGE_KEY, JSON.stringify(confirmations))
}

/** Celles de ce livreur, dans l'ordre de ses appuis. Un autre livreur a pu laisser les siennes sur le même téléphone. */
export function pendingConfirmationsOf(courierId: string): PendingConfirmation[] {
  return readAll().filter((confirmation) => confirmation.courierId === courierId)
}

export function keepConfirmation(confirmation: PendingConfirmation): void {
  writeAll([...readAll(), confirmation])
}

export function dropConfirmation({ courierId, missionId, action }: PendingConfirmation): void {
  const isAnother = (kept: PendingConfirmation) =>
    kept.courierId !== courierId || kept.missionId !== missionId || kept.action !== action
  writeAll(readAll().filter(isAnother))
}
