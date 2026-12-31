import { useState } from 'react'
import { useAuth } from '../auth/authContext'
import { Notice } from '../components/Notice'
import { logo } from '../components/pictures'

/** Le premier écran : la connexion se fait ensuite sur la page de Keycloak, dans le navigateur du téléphone. */
export function LoginPage() {
  const { notice, login } = useAuth()
  const [isOpening, setIsOpening] = useState(false)

  const openKeycloak = async () => {
    setIsOpening(true)
    await login()
    setIsOpening(false)
  }

  return (
    <>
      <main className="centered">
        <img src={logo} alt="GoodFood" className="login-logo" />
        <h1>Espace livreur</h1>
        <p>Vos courses, du restaurant au client.</p>
      </main>
      <footer className="bottom">
        {notice && <Notice icon="circle-x">{notice}</Notice>}
        <button type="button" className="primary" onClick={openKeycloak} disabled={isOpening}>
          {isOpening ? 'Ouverture…' : 'Se connecter'}
        </button>
      </footer>
    </>
  )
}
