import type { ReactNode } from 'react'
import { Icon, type IconName } from './Icon'

interface NoticeProps {
  icon: IconName
  children: ReactNode
  /** Le geste qui règle le problème, quand il y en a un. */
  action?: { label: string; onClick: () => void }
}

/** Un message pour le livreur. Un lecteur d'écran le lit dès qu'il apparaît. */
export function Notice({ icon, children, action }: NoticeProps) {
  return (
    <div className="notice" role="status">
      <Icon name={icon} />
      <p>{children}</p>
      {action && (
        <button type="button" className="notice-action" onClick={action.onClick}>
          {action.label}
        </button>
      )}
    </div>
  )
}
