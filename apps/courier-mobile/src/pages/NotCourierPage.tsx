import { ProfileMenu } from '../components/ProfileMenu'

/** Un client ou un gérant s'est connecté : Delivery ne montre les courses qu'aux livreurs. */
export function NotCourierPage() {
  return (
    <>
      <header className="home-header">
        <h1>Compte non livreur</h1>
        <ProfileMenu />
      </header>
      <main className="page">
        <p>Ce compte n’est pas celui d’un livreur. Déconnectez-vous, puis revenez avec un compte livreur.</p>
      </main>
    </>
  )
}
