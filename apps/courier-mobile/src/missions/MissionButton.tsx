import { Notice } from '../components/Notice'
import { useHasSettled } from './useHasSettled'

interface MissionButtonProps {
  label: string
  onPress: () => void
  /** Affiché à la place du nom tant que le dernier appui attend sa réponse : le bouton ne répond pas d'ici là. */
  busyLabel?: string | false
  /** Pourquoi le dernier appui n'a pas abouti. */
  failure?: string
}

/** Le seul bouton d'une course : ce que le livreur a à faire maintenant. */
export function MissionButton({ label, onPress, busyLabel, failure }: MissionButtonProps) {
  const hasSettled = useHasSettled(label)
  const press = () => {
    if (hasSettled()) onPress()
  }
  return (
    <>
      {failure && <Notice icon="circle-x">{failure}</Notice>}
      <button type="button" className="primary" onClick={press} disabled={Boolean(busyLabel)}>
        {busyLabel || label}
      </button>
    </>
  )
}
