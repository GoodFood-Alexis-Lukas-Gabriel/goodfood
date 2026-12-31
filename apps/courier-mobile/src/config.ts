/**
 * L'adresse de GoodFood, vue du téléphone : la gateway du PC, par le câble USB (README, « Lancer l'appli »). Keycloak
 * n'accepte que cette adresse, et Android ne permet l'HTTP sans chiffrement que pour elle (network_security_config.xml).
 */
export const GOODFOOD_URL = 'http://localhost:8080'
