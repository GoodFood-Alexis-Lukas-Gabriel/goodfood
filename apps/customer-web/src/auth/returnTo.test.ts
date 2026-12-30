import { describe, expect, it } from 'vitest'
import { safeReturnTo } from './returnTo'

describe('safeReturnTo', () => {
  it('garde un chemin du site, avec ses paramètres', () => {
    expect(safeReturnTo('/commandes/42?vue=detail')).toBe('/commandes/42?vue=detail')
  })

  it.each(['//exemple.com', '/\\exemple.com', 'https://exemple.com', 'javascript:alert(1)', '', null, undefined])(
    "ramène à l'accueil plutôt que vers %s",
    (requested) => {
      expect(safeReturnTo(requested)).toBe('/')
    },
  )
})
