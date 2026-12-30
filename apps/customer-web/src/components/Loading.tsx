/** Indique qu'une donnée arrive ; un lecteur d'écran l'annonce. */
export function Loading({ label = 'Chargement' }: { label?: string }) {
  return (
    <p className="loading" role="status">
      <span className="spinner" aria-hidden="true" />
      {label}…
    </p>
  )
}
