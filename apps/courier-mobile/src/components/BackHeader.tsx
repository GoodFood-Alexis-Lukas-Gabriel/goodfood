import { Link } from 'react-router'
import { Icon } from './Icon'

/** Le haut d'une page ouverte depuis la liste : le retour, et ce que le livreur doit faire. */
export function BackHeader({ title }: { title: string }) {
  return (
    <header className="back-header">
      <Link to="/" replace className="round-button" aria-label="Retour aux courses">
        <Icon name="chevron-left" />
      </Link>
      <h1>{title}</h1>
    </header>
  )
}
