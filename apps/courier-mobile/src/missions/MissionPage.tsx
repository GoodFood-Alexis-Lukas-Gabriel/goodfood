import { useParams } from 'react-router'
import type { Mission } from '../api/contract'
import { BackHeader } from '../components/BackHeader'
import { Loading } from '../components/Loading'
import { MissionDelivered } from './MissionDelivered'
import { MissionInProgress } from './MissionInProgress'
import { MissionOffer } from './MissionOffer'
import { useMissions } from './missionsContext'
import { OutdatedNotice } from './OutdatedNotice'
import { useMissionAction } from './useMissionAction'

/** Une course, avec l'écran de l'étape où elle en est. */
export function MissionPage() {
  const { missionId = '' } = useParams()
  const { lists, isOutdated, deliveredId } = useMissions()
  const state = useMissionAction(missionId)
  const isThisOne = ({ id }: Mission) => id === missionId

  if (deliveredId === missionId) return <MissionDelivered />

  const inProgress = lists?.inProgress.find(isThisOne)
  if (inProgress) return <MissionInProgress mission={inProgress} state={state} />

  const offer = lists?.available.find(isThisOne)
  if (offer) return <MissionOffer mission={offer} state={state} />

  return (
    <>
      <BackHeader title="Course" />
      <main className="page">
        {/* Prise par un autre livreur, par exemple : la raison du refus reste affichée quand la course disparaît. */}
        {lists && <p>{state.failure?.isRefused ? state.failure.message : 'Cette course n’est plus dans la liste.'}</p>}
        {!lists && isOutdated && <OutdatedNotice />}
        {!lists && !isOutdated && <Loading label="Chargement de la course" />}
      </main>
    </>
  )
}
