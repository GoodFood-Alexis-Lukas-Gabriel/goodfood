import { useParams } from 'react-router'
import type { Mission } from '../api/contract'
import { BackHeader } from '../components/BackHeader'
import { Loading } from '../components/Loading'
import { MissionDelivered } from './MissionDelivered'
import { MissionInProgress } from './MissionInProgress'
import { MissionOffer } from './MissionOffer'
import { useMissions } from './missionsContext'
import { OutdatedNotice } from './OutdatedNotice'
import { useAcceptance } from './useAcceptance'

/** Une course, avec l'écran de l'étape où elle en est. */
export function MissionPage() {
  const { missionId = '' } = useParams()
  const { lists, isOutdated, deliveredIds, refusals } = useMissions()
  const acceptance = useAcceptance(missionId)
  const isThisOne = ({ id }: Mission) => id === missionId
  const refusal = refusals.find((refused) => refused.missionId === missionId)?.message

  if (deliveredIds.includes(missionId)) return <MissionDelivered />

  const inProgress = lists?.inProgress.find(isThisOne)
  if (inProgress) return <MissionInProgress mission={inProgress} refusal={refusal} />

  const offer = lists?.available.find(isThisOne)
  if (offer) return <MissionOffer mission={offer} acceptance={acceptance} />

  // Prise par un autre livreur, par exemple : la raison du refus reste affichée quand la course disparaît.
  const whyItIsGone = refusal ?? (acceptance.failure?.isRefused ? acceptance.failure.message : undefined)
  return (
    <>
      <BackHeader title="Course" />
      <main className="page">
        {lists && <p>{whyItIsGone ?? 'Cette course n’est plus dans la liste.'}</p>}
        {!lists && isOutdated && <OutdatedNotice />}
        {!lists && !isOutdated && <Loading label="Chargement de la course" />}
      </main>
    </>
  )
}
