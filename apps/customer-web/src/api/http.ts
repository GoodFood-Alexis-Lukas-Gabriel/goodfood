import { config } from '../config'

/** Statut donné à une requête qui n'a reçu aucune réponse (réseau coupé, gateway arrêtée). */
export const NO_RESPONSE = 0

/** Une réponse en erreur de la gateway ou d'un service, au format problem+json quand il y a un corps. */
export class ApiError extends Error {
  readonly status: number
  readonly title: string | undefined
  readonly detail: string | undefined
  /** La commande qu'Order a déjà créée avec la même clé d'idempotence (409). */
  readonly orderId: string | undefined

  constructor(status: number, title?: string, detail?: string, orderId?: string) {
    super(detail ?? title ?? `Erreur ${status}`)
    this.name = 'ApiError'
    this.status = status
    this.title = title
    this.detail = detail
    this.orderId = orderId
  }
}

interface ProblemDetails {
  title?: string | null
  detail?: string | null
  orderId?: string
}

async function readProblem(response: Response): Promise<ProblemDetails> {
  // Certaines erreurs de la gateway n'ont pas de corps (403 du CORS, 400, 414).
  try {
    return (await response.json()) as ProblemDetails
  } catch {
    return {}
  }
}

export interface ApiRequest {
  token: string
  method?: 'GET' | 'POST'
  body?: unknown
  headers?: Record<string, string>
  /** Coupe la requête, et la connexion si la réponse est encore en cours. */
  signal?: AbortSignal
}

/** Appelle la gateway avec le jeton de la personne. Une réponse en erreur, ou aucune réponse, devient une ApiError. */
export async function callGateway(path: string, request: ApiRequest): Promise<Response> {
  const headers: Record<string, string> = {
    Accept: 'application/json',
    Authorization: `Bearer ${request.token}`,
    ...request.headers,
  }
  if (request.body !== undefined) {
    headers['Content-Type'] = 'application/json'
  }

  let response: Response
  try {
    response = await fetch(`${config.gatewayUrl}${path}`, {
      method: request.method ?? 'GET',
      headers,
      body: request.body === undefined ? undefined : JSON.stringify(request.body),
      signal: request.signal,
    })
  } catch {
    throw new ApiError(NO_RESPONSE)
  }

  if (!response.ok) {
    const problem = await readProblem(response)
    throw new ApiError(response.status, problem.title ?? undefined, problem.detail ?? undefined, problem.orderId)
  }
  return response
}

/** Appelle la gateway, et rend le corps JSON de la réponse. */
export async function apiRequest<T>(path: string, request: ApiRequest): Promise<T> {
  const response = await callGateway(path, request)
  return (await response.json()) as T
}

/** La phrase à montrer à la personne pour une erreur, sans détail technique. */
export function errorMessage(error: unknown): string {
  if (!(error instanceof ApiError)) {
    return 'Une erreur inattendue est survenue. Réessayez.'
  }
  switch (error.status) {
    case NO_RESPONSE:
      return 'Le serveur ne répond pas. Vérifiez votre connexion, puis réessayez.'
    case 401:
      return 'Votre session a expiré. Reconnectez-vous pour continuer.'
    case 403:
      return "Vous n'avez pas accès à cette page."
    case 502:
    case 503:
    case 504:
      return error.detail ?? 'Le service est momentanément indisponible. Réessayez dans un instant.'
    default:
      return error.detail ?? error.title ?? 'La demande a échoué. Réessayez.'
  }
}
