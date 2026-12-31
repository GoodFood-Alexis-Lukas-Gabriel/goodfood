import type { Mission } from '../api/contract'
import { Icon } from '../components/Icon'

const STEPS = ['Acceptée', 'Récupérée', 'Livrée']

const STEPS_DONE: Record<Mission['status'], number> = {
  AVAILABLE: 0,
  ACCEPTED: 1,
  PICKED_UP: 2,
  // La première position après la récupération fait passer la course en route : rien de neuf pour le livreur.
  IN_TRANSIT: 2,
  DELIVERED: 3,
}

/** Où en est la course : une pastille par étape, cochée quand elle est faite. */
export function MissionSteps({ status }: { status: Mission['status'] }) {
  return (
    <ol className="steps" aria-label="Avancement de la course">
      {STEPS.map((step, index) => {
        const isDone = index < STEPS_DONE[status]
        return (
          <li key={step} className={isDone ? 'step step-done' : 'step'}>
            <span className="step-dot">{isDone && <Icon name="check" />}</span>
            {step}
            <span className="visually-hidden">{isDone ? ' : fait' : ' : à faire'}</span>
          </li>
        )
      })}
    </ol>
  )
}
