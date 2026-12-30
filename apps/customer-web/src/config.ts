/**
 * Adresses que le site lit au lancement. Dans le cluster, la gateway sert aussi le site : ses adresses se déduisent de
 * celle de la page, et la même image marche partout. En développement, le site a sa propre adresse : voir env.example.
 */
const gatewayUrl: string = import.meta.env.VITE_GATEWAY_URL || window.location.origin

export const config = {
  gatewayUrl,
  oidcAuthority: import.meta.env.VITE_OIDC_AUTHORITY || `${gatewayUrl}/realms/goodfood`,
  oidcClientId: import.meta.env.VITE_OIDC_CLIENT_ID || 'goodfood-web',
}
