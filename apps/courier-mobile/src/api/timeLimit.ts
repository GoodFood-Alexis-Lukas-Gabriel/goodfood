/** Un peu plus que les 10 secondes que la gateway laisse à un service : sa réponse d'erreur arrive donc avant. */
export const RESPONSE_TIME_LIMIT_MS = 15_000

/** Personne n'a répondu : réseau coupé, GoodFood arrêté, ou appel resté sans réponse. */
export class NoResponseError extends Error {
  constructor() {
    super('Aucune réponse')
    this.name = 'NoResponseError'
  }
}

/**
 * Attend un appel, mais pas plus de 15 secondes. Capacitor envoie les POST sans limite de temps et ignore l'ordre
 * d'arrêt de fetch (`signal`) : sans cette limite, un appel dans un tunnel bloquerait tout ce qui attend sa réponse.
 */
export async function withTimeLimit<T>(call: Promise<T>): Promise<T> {
  let timer: ReturnType<typeof setTimeout> | undefined
  const tooLate = new Promise<never>((_, reject) => {
    timer = setTimeout(() => reject(new NoResponseError()), RESPONSE_TIME_LIMIT_MS)
  })
  try {
    return await Promise.race([call, tooLate])
  } finally {
    clearTimeout(timer)
  }
}
