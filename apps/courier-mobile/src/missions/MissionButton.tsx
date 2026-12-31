import { Notice } from '../components/Notice'
import type { MissionAction } from './missionsContext'
import { useHasSettled } from './useHasSettled'
import type { MissionActionState } from './useMissionAction'

interface MissionButtonProps {
  action: MissionAction
  label: string
  state: MissionActionState
}

/** Le seul bouton d'une course : ce que le livreur a à faire maintenant. */
export function MissionButton({ action, label, state: { run, isBusy, failure } }: MissionButtonProps) {
  const hasSettled = useHasSettled(action)
  const press = () => {
    if (hasSettled()) void run(action)
  }
  return (
    <>
      {failure?.action === action && <Notice icon="circle-x">{failure.message}</Notice>}
      <button type="button" className="primary" onClick={press} disabled={isBusy}>
        {isBusy ? 'Envoi…' : label}
      </button>
    </>
  )
}
