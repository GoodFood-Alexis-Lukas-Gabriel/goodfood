import { Icon } from '../components/Icon'
import { ORDER_STEPS, stepIndex } from './orderStatus'

/** Les étapes de la commande : une pastille chacune, celle en cours mise en avant. */
export function OrderSteps({ status }: { status: string }) {
  const reached = stepIndex(status)
  return (
    <ol className="steps" aria-label="Avancement de la commande">
      {ORDER_STEPS.map((step, index) => {
        const state = index < reached ? 'done' : index === reached ? 'current' : 'todo'
        return (
          <li key={step.status} className={`step step-${state}`} aria-current={state === 'current' ? 'step' : undefined}>
            <span className="step-dot">
              <Icon name={state === 'done' ? 'check' : step.icon} />
            </span>
            <span className="step-label">{step.label}</span>
          </li>
        )
      })}
    </ol>
  )
}
