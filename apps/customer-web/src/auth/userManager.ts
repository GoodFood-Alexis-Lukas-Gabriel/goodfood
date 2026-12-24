import { InMemoryWebStorage, UserManager, WebStorageStateStore } from 'oidc-client-ts'
import { config } from '../config'

/** Page où Keycloak renvoie la personne après la connexion (route de CallbackPage). */
export const CALLBACK_PATH = '/connexion/retour'

/**
 * Connexion par Keycloak : flux « authorization code » avec PKCE, client public goodfood-web.
 */
export const userManager = new UserManager({
  authority: config.oidcAuthority,
  client_id: config.oidcClientId,
  redirect_uri: `${window.location.origin}${CALLBACK_PATH}`,
  post_logout_redirect_uri: window.location.origin,
  scope: 'openid profile',
  // Le jeton reste en mémoire, jamais dans localStorage ni sessionStorage : un script injecté dans
  // la page ne l'y trouve pas, et il disparaît avec l'onglet. Après un rechargement, la session
  // Keycloak reconnecte la personne d'un clic, sans mot de passe.
  userStore: new WebStorageStateStore({ store: new InMemoryWebStorage() }),
  // Le jeton vaut 5 minutes : il est renouvelé avant la fin, avec le jeton de rafraîchissement.
  automaticSilentRenew: true,
})
