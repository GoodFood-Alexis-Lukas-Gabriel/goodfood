import { Browser } from '@capacitor/browser'
import { InMemoryWebStorage, UserManager, WebStorageStateStore, type INavigator } from 'oidc-client-ts'
import { GOODFOOD_URL } from '../config'

/** L'adresse par laquelle Keycloak rend la main à l'appli : connue de Keycloak et d'Android (AndroidManifest.xml). */
export const LOGIN_RETURN_URL = 'goodfood://callback'

/**
 * Ouvre la page de Keycloak dans le navigateur du téléphone, au lieu de remplacer celle de l'appli. Ne jamais appeler
 * Browser.close() : l'adresse de retour ferme déjà ce navigateur, et le refermer laisse une page vide sur l'appli.
 */
const phoneBrowser: INavigator = {
  prepare: async () => ({
    navigate: async ({ url }) => {
      await Browser.open({ url })
      return { url }
    },
    close: () => {},
  }),
  callback: async () => {},
}

/** Connexion par Keycloak : flux « authorization code » avec PKCE, client public goodfood-mobile. */
export const userManager = new UserManager(
  {
    authority: `${GOODFOOD_URL}/realms/goodfood`,
    client_id: 'goodfood-mobile',
    redirect_uri: LOGIN_RETURN_URL,
    scope: 'openid profile',
    // Le jeton reste en mémoire, comme sur le site : il disparaît quand l'appli se ferme.
    userStore: new WebStorageStateStore({ store: new InMemoryWebStorage() }),
    // Sans réseau, un renouvellement lancé d'avance échouerait et déconnecterait la personne en pleine course. L'appli
    // renouvelle donc le jeton quand la gateway le refuse (session.ts).
    automaticSilentRenew: false,
    // Keycloak répond à la révocation sans contenu, et Capacitor présente cette réponse vide comme du texte.
    revokeTokenAdditionalContentTypes: ['text/plain'],
  },
  phoneBrowser,
)
