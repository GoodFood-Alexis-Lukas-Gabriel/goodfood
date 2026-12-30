import { useLocation } from 'react-router'

/** Affiche l'adresse où le routeur est arrivé : un test y lit une redirection. */
export function CurrentLocation() {
  const location = useLocation()
  return <p data-testid="location">{location.pathname + location.search}</p>
}
