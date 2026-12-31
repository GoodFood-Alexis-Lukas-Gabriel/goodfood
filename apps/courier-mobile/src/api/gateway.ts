import { accessToken, renewAccessToken } from '../auth/session'
import { GOODFOOD_URL } from '../config'
import type { Problem } from './contract'
import { NoResponseError, withTimeLimit } from './timeLimit'

/** Un refus ou une panne que la gateway ou un service a annoncé. */
export class GatewayError extends Error {
  readonly status: number
  /** Le code de Delivery (Problem.code). Absent quand la gateway a répondu elle-même. */
  readonly code: string | undefined

  constructor(status: number, code?: string) {
    super(code ?? `Erreur ${status}`)
    this.name = 'GatewayError'
    this.status = status
    this.code = code
  }
}

interface GatewayRequest {
  method: 'GET' | 'POST'
  path: string
  body?: unknown
}

interface Answer {
  status: number
  ok: boolean
  /** Absent quand la réponse est vide, ou n'est pas du JSON (certaines erreurs de la gateway). */
  content: unknown
}

export function get<T>(path: string): Promise<T> {
  return call<T>({ method: 'GET', path })
}

export function post<T>(path: string, body?: unknown): Promise<T> {
  return call<T>({ method: 'POST', path, body })
}

/** Appelle la gateway. Un jeton refusé est renouvelé, et l'appel rejoué une seule fois. */
async function call<T>(request: GatewayRequest): Promise<T> {
  const token = await accessToken()
  let answer = await send(request, token)
  if (answer.status === 401) {
    answer = await send(request, await renewAccessToken(token))
  }
  if (!answer.ok) {
    throw new GatewayError(answer.status, (answer.content as Problem | undefined)?.code)
  }
  return answer.content as T
}

async function send({ method, path, body }: GatewayRequest, token: string): Promise<Answer> {
  const headers: Record<string, string> = { Accept: 'application/json', Authorization: `Bearer ${token}` }
  if (body !== undefined) headers['Content-Type'] = 'application/json'

  const exchange = async () => {
    const response = await fetch(`${GOODFOOD_URL}${path}`, { method, headers, body: JSON.stringify(body) })
    return { status: response.status, ok: response.ok, content: readJson(await response.text()) }
  }
  try {
    return await withTimeLimit(exchange())
  } catch {
    throw new NoResponseError()
  }
}

function readJson(text: string): unknown {
  try {
    return JSON.parse(text)
  } catch {
    return undefined
  }
}
