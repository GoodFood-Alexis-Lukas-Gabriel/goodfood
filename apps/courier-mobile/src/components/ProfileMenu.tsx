import { useState } from 'react'
import { useAuth } from '../auth/authContext'
import { useMissions } from '../missions/missionsContext'
import { Icon } from './Icon'
import { Notice } from './Notice'

/** L'icône de profil, et le menu qu'elle ouvre. Un appui à côté le referme (attribut `popover`). */
export function ProfileMenu() {
  const { courier, logout } = useAuth()
  const { pending } = useMissions()
  const hasPendingStep = pending.length > 0
  const [isLeaving, setIsLeaving] = useState(false)
  const [isRefused, setIsRefused] = useState(false)

  const signOut = async () => {
    setIsLeaving(true)
    setIsRefused(false)
    try {
      await logout()
    } catch {
      setIsRefused(true)
      setIsLeaving(false)
    }
  }

  return (
    <>
      <button type="button" className="round-button" popoverTarget="profile-menu" aria-label="Mon compte">
        <Icon name="user-round" />
      </button>
      <div id="profile-menu" className="profile-menu" popover="auto">
        <p>{courier?.displayName}</p>
        <button type="button" onClick={signOut} disabled={isLeaving || hasPendingStep}>
          <Icon name="log-out" />
          Se déconnecter
        </button>
        {hasPendingStep && (
          <Notice icon="wifi-off">Une étape de votre course attend d’être envoyée. Vous pourrez vous déconnecter ensuite.</Notice>
        )}
        {/* Sans réponse de Keycloak, la session y resterait ouverte pour le livreur suivant (session.ts). */}
        {isRefused && <Notice icon="wifi-off">GoodFood ne répond pas : réessayez avec du réseau.</Notice>}
      </div>
    </>
  )
}
