import { ErrorResponse } from 'oidc-client-ts'
import { withTimeLimit } from '../api/timeLimit'
import { userManager } from './userManager'

/** La connexion est finie : la personne doit se reconnecter. */
export class SessionEndedError extends Error {
  constructor() {
    super('Connexion terminée')
    this.name = 'SessionEndedError'
  }
}

export async function accessToken(): Promise<string> {
  const user = await userManager.getUser()
  if (!user) throw new SessionEndedError()
  return user.access_token
}

/** Le renouvellement en cours : les appels refusés au même moment l'attendent, au lieu d'en lancer un chacun. */
let renewal: Promise<string> | null = null

/** Un jeton neuf, à la place de celui que la gateway vient de refuser. */
export async function renewAccessToken(refusedToken: string): Promise<string> {
  const currentToken = await accessToken()
  const alreadyRenewed = currentToken !== refusedToken
  if (alreadyRenewed) return currentToken

  renewal ??= askKeycloakForToken().finally(() => {
    renewal = null
  })
  return renewal
}

/** Reconnaît un jeton demandé avant une déconnexion et arrivé après. */
let closedSessions = 0

/**
 * Seul un refus de Keycloak termine la connexion. Une panne ou un réseau coupé n'en sont pas un : le livreur reste
 * connecté, et l'appel échoue comme n'importe quel autre (AUTH-6 de docs/test-strategy.md).
 */
async function askKeycloakForToken(): Promise<string> {
  const closedBefore = closedSessions
  const exchange = userManager.signinSilent().then(async () => {
    // Le livreur est parti entre-temps, et la bibliothèque vient de le reconnecter.
    const cameTooLate = closedSessions !== closedBefore
    if (cameTooLate) await userManager.removeUser()
  })
  try {
    await withTimeLimit(exchange)
  } catch (error) {
    const refusedByKeycloak = error instanceof ErrorResponse && error.error === 'invalid_grant'
    if (!refusedByKeycloak) throw error
    await userManager.removeUser()
    throw new SessionEndedError()
  }
  return accessToken()
}

/**
 * Ferme la session chez Keycloak, puis oublie le jeton. Sans réponse de Keycloak, la personne reste connectée : la
 * session resterait ouverte, et le livreur suivant entrerait sous son nom.
 *
 * Par révocation, et non par la page de déconnexion comme sur le site : l'adresse de cette page contient un jeton, et
 * Android écrit dans son journal les adresses qu'il ouvre.
 */
export async function endSession(): Promise<void> {
  try {
    await withTimeLimit(userManager.revokeTokens(['refresh_token']))
  } catch (error) {
    const alreadyClosed = error instanceof ErrorResponse && error.error === 'invalid_token'
    if (!alreadyClosed) throw error
  }
  closedSessions += 1
  await userManager.removeUser()
}
