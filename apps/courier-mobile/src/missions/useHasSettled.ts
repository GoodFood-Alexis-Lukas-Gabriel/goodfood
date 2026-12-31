import { useEffect, useRef } from 'react'

const SETTLING_TIME_MS = 1_000

/**
 * Dit si le bouton est à l'écran depuis au moins une seconde. Les boutons d'une course se suivent au même endroit : un double
 * appui sur « Commande récupérée » confirmerait aussi la remise, qui ne s'annule pas.
 */
export function useHasSettled(step?: string): () => boolean {
  const shownSince = useRef(0)
  useEffect(() => {
    // Pas l'heure du téléphone : elle peut reculer, et le bouton ne répondrait plus.
    shownSince.current = performance.now()
  }, [step])
  return () => performance.now() - shownSince.current >= SETTLING_TIME_MS
}
