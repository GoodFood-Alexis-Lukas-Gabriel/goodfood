/**
 * Adresses que le site lit au lancement (voir env.example). Vite les écrit dans le code livré :
 * aucune n'est secrète.
 */
function required(name: string, value: string | undefined): string {
  if (!value) {
    throw new Error(`Configuration absente : définir ${name} (voir env.example).`)
  }
  return value
}

export const config = {
  gatewayUrl: required('VITE_GATEWAY_URL', import.meta.env.VITE_GATEWAY_URL),
  oidcAuthority: required('VITE_OIDC_AUTHORITY', import.meta.env.VITE_OIDC_AUTHORITY),
  oidcClientId: required('VITE_OIDC_CLIENT_ID', import.meta.env.VITE_OIDC_CLIENT_ID),
}
