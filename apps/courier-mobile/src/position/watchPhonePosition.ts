import { Geolocation, type PermissionStatus } from '@capacitor/geolocation'
import type { Position } from '../api/contract'

/** Quatre positions de suite peuvent manquer au client avant qu'il voie « Hors direct » (30 secondes, décision D-49). */
export const POSITION_INTERVAL_MS = 5_000

/** Quatre positions de suite manquent : il s'est passé quelque chose. */
export const SILENCE_LIMIT_MS = 4 * POSITION_INTERVAL_MS

/** Pourquoi le téléphone ne donne pas sa position à l'appli. */
export type PositionProblem =
  /** Refusée. Android peut encore poser la question. */
  | 'refused'
  /** Android ne posera plus la question : la position se donne dans les réglages du téléphone. */
  | 'blocked'
  /** Donnée à quelques kilomètres près : elle placerait le livreur au mauvais endroit. */
  | 'approximate-only'
  /** La localisation est coupée pour tout le téléphone. */
  | 'location-off'

export interface PhonePositionListener {
  onPosition: (position: Position) => void
  onProblem: (problem: PositionProblem) => void
}

export interface PhonePositionWatch {
  /** Redemande l'autorisation à la personne. */
  askAgain: () => void
  stop: () => void
}

/** Codes d'erreur de @capacitor/geolocation (README du plugin, « Errors »). Les autres sont passagers. */
const PROBLEM_BY_ERROR_CODE: Record<string, PositionProblem> = {
  'OS-PLUG-GLOC-0003': 'refused',
  'OS-PLUG-GLOC-0007': 'location-off',
  'OS-PLUG-GLOC-0009': 'location-off',
  'OS-PLUG-GLOC-0017': 'location-off',
}

/**
 * Écoute le GPS du téléphone. Le plugin se tait quand la localisation est coupée en pleine course, et s'arrête quand la
 * première position tarde : après 20 secondes sans position, l'écoute repart. Seul askAgain redemande l'autorisation
 * après un refus.
 */
export function watchPhonePosition({ onPosition, onProblem }: PhonePositionListener): PhonePositionWatch {
  // Chaque départ de l'écoute a un numéro : un départ dépassé par un autre, ou par l'arrêt, s'efface tout seul.
  let latestStart = 0
  let watchId: string | null = null
  let silenceTimer: ReturnType<typeof setTimeout> | undefined

  const expectPosition = () => {
    clearTimeout(silenceTimer)
    silenceTimer = setTimeout(() => void start({ mayAsk: false }), SILENCE_LIMIT_MS)
  }

  const stopWatching = () => {
    latestStart += 1
    clearTimeout(silenceTimer)
    if (watchId !== null) clearWatch(watchId)
    watchId = null
  }

  const start = async ({ mayAsk }: { mayAsk: boolean }) => {
    stopWatching()
    const thisStart = latestStart
    const isOutdated = () => thisStart !== latestStart

    const problem = await findProblem(mayAsk)
    if (isOutdated()) return
    expectPosition()
    if (problem) {
      onProblem(problem)
      return
    }

    const options = { enableHighAccuracy: true, interval: POSITION_INTERVAL_MS, timeout: SILENCE_LIMIT_MS }
    const id = await Geolocation.watchPosition(options, (phonePosition, error) => {
      if (isOutdated()) return
      if (phonePosition) {
        expectPosition()
        const { longitude, latitude } = phonePosition.coords
        onPosition({ longitude, latitude, recordedAt: new Date(phonePosition.timestamp).toISOString() })
      }
      const problemMet = PROBLEM_BY_ERROR_CODE[error?.code]
      if (problemMet) onProblem(problemMet)
    })
    if (isOutdated()) clearWatch(id)
    else watchId = id
  }

  void start({ mayAsk: true })
  return { askAgain: () => void start({ mayAsk: true }), stop: stopWatching }
}

function clearWatch(id: string) {
  // Le plugin a pu arrêter cette écoute lui-même : elle est alors inconnue, et il n'y a rien à faire.
  Geolocation.clearWatch({ id }).catch(() => {})
}

/** Ce qui empêche le téléphone de donner sa position, ou null. */
async function findProblem(mayAsk: boolean): Promise<PositionProblem | null> {
  try {
    const status = await Geolocation.checkPermissions()
    const mustAsk = mayAsk && status.location !== 'granted'
    return problemOf(mustAsk ? await Geolocation.requestPermissions({ permissions: ['location'] }) : status)
  } catch {
    // Le plugin ne lit pas les autorisations quand la localisation du téléphone est coupée : il rend une erreur.
    return 'location-off'
  }
}

function problemOf({ location, coarseLocation }: PermissionStatus): PositionProblem | null {
  if (location === 'granted') return null
  if (location === 'denied') return 'blocked'
  return coarseLocation === 'granted' ? 'approximate-only' : 'refused'
}
