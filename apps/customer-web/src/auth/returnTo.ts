/**
 * Page où revenir après la connexion. Seul un chemin de ce site est accepté : une adresse comme
 * « //exemple.com » ou « /\exemple.com » ferait quitter GoodFood juste après la connexion.
 */
export function safeReturnTo(requested: string | null | undefined): string {
  const leavesTheSite = !requested || !requested.startsWith('/') || requested.startsWith('//') || requested.startsWith('/\\')
  return leavesTheSite ? '/' : requested
}

/** Message laissé à la page de connexion quand Keycloak n'a pas pu connecter la personne. */
export interface LoginPageState {
  failure?: string
}
