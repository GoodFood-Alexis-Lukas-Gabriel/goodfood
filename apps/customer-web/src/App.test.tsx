import { screen } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { App } from './App'
import { renderPage, signedIn, stubGateway } from './test/render'

afterEach(() => {
  localStorage.clear()
  vi.unstubAllGlobals()
})

describe('App', () => {
  it('ouvre la liste des restaurants à l’accueil', async () => {
    stubGateway({ '/catalog/restaurants': Response.json([]) })
    renderPage(<App />, { at: '/', path: '/*' })

    expect(await screen.findByRole('heading', { name: 'Restaurants' })).toBeInTheDocument()
  })

  it('répond à une adresse inconnue par une page introuvable', () => {
    renderPage(<App />, { at: '/nulle-part', path: '/*' })

    expect(screen.getByRole('heading', { name: 'Page introuvable' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Retour aux restaurants' })).toHaveAttribute('href', '/')
  })

  it('montre la page de connexion sans exiger de connexion', () => {
    renderPage(<App />, { at: '/connexion', path: '/*', auth: signedIn({ customer: null }) })

    expect(screen.getByRole('heading', { name: 'Connexion' })).toBeInTheDocument()
  })
})
