import { Notice } from '../components/Notice'
import { isOnMap } from '../map/lilleMap'
import type { PositionSharing } from './usePositionSharing'
import type { PositionProblem } from './watchPhonePosition'

const PROBLEMS: Record<PositionProblem, { message: string; canAskAgain: boolean }> = {
  refused: { message: 'Le client ne vous voit pas : la position est coupée.', canAskAgain: true },
  'approximate-only': { message: 'Le client ne vous voit pas : l’appli a besoin de votre position exacte.', canAskAgain: true },
  blocked: {
    message: 'Le client ne vous voit pas. Donnez votre position exacte à GoodFood Livreur dans les réglages d’Android.',
    canAskAgain: false,
  },
  // Rien à demander : l'appli reprend seule quand la localisation revient.
  'location-off': { message: 'Le client ne vous voit pas : la localisation du téléphone est coupée.', canAskAgain: false },
}

/** Ce que le livreur doit savoir de sa position. Rien, quand tout va bien : la livraison reste possible sans elle. */
export function PositionNotice({ sharing: { position, problem, isShared, askAgain } }: { sharing: PositionSharing }) {
  if (problem) {
    const { message, canAskAgain } = PROBLEMS[problem]
    return (
      <Notice icon="map-pin-off" action={canAskAgain ? { label: 'Autoriser', onClick: askAgain } : undefined}>
        {message}
      </Notice>
    )
  }
  if (position && !isOnMap(position)) {
    return <Notice icon="map-pin">Vous êtes en dehors de la carte.{isShared && ' Votre position est bien envoyée.'}</Notice>
  }
  return null
}
