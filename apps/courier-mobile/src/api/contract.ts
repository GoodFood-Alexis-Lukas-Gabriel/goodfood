import type { components } from '../../../customer-web/src/api/generated/delivery'

// Les types du contrat de Delivery, générés dans le site (npm run contracts) : l'appli s'en sert sans les recopier.
type Schemas = components['schemas']

export type Mission = Schemas['Delivery']
export type Address = Schemas['Address']
export type Position = Schemas['Position']
export type Route = Schemas['Route']
export type Problem = Schemas['Problem']
