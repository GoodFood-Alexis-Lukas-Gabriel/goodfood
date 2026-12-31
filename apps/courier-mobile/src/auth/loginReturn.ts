import { App } from '@capacitor/app'
import { LOGIN_RETURN_URL } from './userManager'

/** Gardé dans le téléphone : Android peut arrêter l'appli pendant que la page de Keycloak est ouverte. */
const LOGIN_STARTED_KEY = 'loginStarted'

/** À appeler quand la connexion commence : sans cela, l'adresse de retour est ignorée. */
export function expectLoginReturn(): void {
  localStorage.setItem(LOGIN_STARTED_KEY, 'true')
}

/**
 * Prévient quand Keycloak rend la main à l'appli. Une adresse de retour ne sert qu'une fois, mais l'appli peut la recevoir
 * plusieurs fois : au démarrage puis par l'événement, ou bien des heures plus tard, quand Android la relance avec
 * l'adresse qui l'avait ouverte. Seul le premier retour après un appui sur « Se connecter » compte.
 */
export function onLoginReturn(finishLogin: (returnUrl: string) => void): () => void {
  const handleOnce = (url: string) => {
    const isExpected = localStorage.getItem(LOGIN_STARTED_KEY) !== null
    if (!isExpected || !url.startsWith(LOGIN_RETURN_URL)) return
    localStorage.removeItem(LOGIN_STARTED_KEY)
    finishLogin(url)
  }
  const listener = App.addListener('appUrlOpen', ({ url }) => handleOnce(url))
  void App.getLaunchUrl().then((launch) => launch && handleOnce(launch.url))
  return () => void listener.then(({ remove }) => remove())
}
