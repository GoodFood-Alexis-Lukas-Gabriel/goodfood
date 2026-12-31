import type { Address } from '../api/contract'

/** « 8 rue des Stations, Lille » : de quoi reconnaître une course dans la liste. */
export const shortAddress = ({ street, city }: Address) => `${street}, ${city}`

/** « 8 rue des Stations, 59000 Lille » : de quoi s'y rendre. */
export const fullAddress = ({ street, postalCode, city }: Address) =>
  `${street}, ${postalCode ? `${postalCode} ` : ''}${city}`
