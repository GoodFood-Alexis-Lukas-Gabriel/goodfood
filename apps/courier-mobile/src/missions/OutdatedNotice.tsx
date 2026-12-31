import { Notice } from '../components/Notice'

/** Les courses n'ont pas pu être relues : l'appli réessaie toute seule. */
export function OutdatedNotice() {
  return <Notice icon="wifi-off">GoodFood ne répond pas. Nouvel essai dans quelques secondes.</Notice>
}
