import type { MouseEvent } from 'react'
import { Link } from 'react-router'
import { happyFruits } from '../components/pictures'
import { useMissions } from './missionsContext'
import { useHasSettled } from './useHasSettled'

/** La course qui vient d'être livrée. */
export function MissionDelivered() {
  const { forgetDelivered } = useMissions()
  const hasSettled = useHasSettled()
  const leave = (event: MouseEvent) => {
    if (hasSettled()) forgetDelivered()
    else event.preventDefault()
  }
  return (
    <>
      <main className="centered">
        <img src={happyFruits} alt="" className="fruits" />
        <h1>Course terminée</h1>
        <p>Merci ! Le client est prévenu.</p>
      </main>
      <footer className="bottom">
        <Link to="/" replace className="primary" onClick={leave}>
          Voir les courses
        </Link>
      </footer>
    </>
  )
}
