import { GatewayError } from '../api/gateway'

/** Les refus de Delivery que le livreur peut rencontrer (Problem.code du contrat). */
const REFUSALS: Record<string, string> = {
  ALREADY_ACCEPTED: 'Un autre livreur a déjà pris cette course.',
  DELIVERY_NOT_FOUND: 'Cette course n’existe plus.',
}

/**
 * Vrai quand Delivery ou la gateway a dit non à l'action. Une panne ou un silence n'en sont pas un : l'action a pu passer.
 * Un 401 non plus : c'est le jeton qui est refusé, et personne n'a regardé l'action.
 */
export function isRefusal(error: unknown): error is GatewayError {
  return error instanceof GatewayError && error.status < 500 && error.status !== 401
}

/** La phrase à montrer quand une action n'a pas abouti, sans détail technique. */
export function failureMessage(error: unknown): string {
  if (!isRefusal(error)) return 'GoodFood ne répond pas. Vérifiez votre réseau, puis réessayez.'
  return REFUSALS[error.code ?? ''] ?? 'GoodFood a refusé cette action.'
}
