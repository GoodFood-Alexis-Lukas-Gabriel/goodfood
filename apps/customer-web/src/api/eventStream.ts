const DATA_FIELD = 'data: '

/**
 * Au-delà, la connexion est tenue pour morte : le réseau peut disparaître sans prévenir le navigateur. Delivery écrit au
 * moins toutes les 15 s, ne serait-ce qu'un commentaire (KEEP_ALIVE_SECONDS, dans son tracking_stream.py).
 */
export const SILENCE_LIMIT_MS = 30_000

function withinSilenceLimit<T>(reading: Promise<T>): Promise<T> {
  return new Promise((resolve, reject) => {
    const timer = setTimeout(() => reject(new Error('Le flux ne dit plus rien.')), SILENCE_LIMIT_MS)
    reading.then(resolve, reject).finally(() => clearTimeout(timer))
  })
}

/**
 * Lit un flux SSE (Server-Sent Events) et rend les données de chaque événement dès qu'il est entier. EventSource, que les
 * navigateurs fournissent pour ça, ne peut pas envoyer l'en-tête Authorization.
 */
export async function* readEventData(body: ReadableStream<Uint8Array<ArrayBuffer>>): AsyncGenerator<string> {
  // Sans TextDecoderStream : dans le moteur de Safari, fermer la lecture à travers lui laisse la connexion ouverte.
  const reader = body.getReader()
  const decoder = new TextDecoder()
  let received = ''
  try {
    for (;;) {
      const { done, value } = await withinSilenceLimit(reader.read())
      if (done) return
      const events = (received + decoder.decode(value, { stream: true })).split('\n\n')
      // Le dernier morceau est un événement dont la fin n'est pas encore arrivée, ou rien.
      received = events.pop() ?? ''
      for (const event of events) {
        const dataLine = event.split('\n').find((line) => line.startsWith(DATA_FIELD))
        if (dataLine !== undefined) yield dataLine.slice(DATA_FIELD.length)
      }
    }
  } finally {
    // Ferme la connexion quand la lecture s'arrête avant la fin du flux. Déjà coupée, il n'y a plus rien à fermer.
    reader.cancel().catch(() => undefined)
  }
}
