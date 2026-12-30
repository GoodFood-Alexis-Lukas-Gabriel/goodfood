import { Icon } from './Icon'

interface ProfileMenuProps {
  name: string
  onSignOut: () => void
}

/**
 * L'icône de profil, et le menu qu'elle ouvre. L'attribut `popover` laisse le navigateur gérer le reste : Échap et un
 * clic à côté ferment le menu, et un lecteur d'écran sait s'il est ouvert.
 */
export function ProfileMenu({ name, onSignOut }: ProfileMenuProps) {
  return (
    <>
      <button type="button" className="profile-button" popoverTarget="profile-menu" aria-label="Mon compte">
        <Icon name="user-round" />
      </button>
      <div id="profile-menu" className="profile-menu" popover="auto">
        <p>{name}</p>
        <button type="button" onClick={onSignOut}>
          <Icon name="log-out" />
          Se déconnecter
        </button>
      </div>
    </>
  )
}
