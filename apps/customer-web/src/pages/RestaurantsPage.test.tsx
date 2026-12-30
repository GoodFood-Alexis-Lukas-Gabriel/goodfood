import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { renderPage, stubGateway } from '../test/render'
import { RestaurantsPage } from './RestaurantsPage'

const lille = { id: 'r1', name: 'Bella Pasta', address: '8 place du Théâtre', city: 'Lille' }

function renderRestaurants() {
  renderPage(<RestaurantsPage />, { at: '/', path: '/' })
}

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('RestaurantsPage', () => {
  it('liste les restaurants, chacun vers son menu', async () => {
    const gateway = stubGateway({ '/catalog/restaurants': Response.json([lille]) })
    renderRestaurants()

    const link = await screen.findByRole('link', { name: 'Bella Pasta' })
    expect(link).toHaveAttribute('href', '/restaurants/r1')
    expect(screen.getByText('8 place du Théâtre, Lille')).toBeInTheDocument()
    expect(gateway.mock.calls[0][1]?.headers).toMatchObject({ Authorization: 'Bearer jeton' })
  })

  it('dit quand aucun restaurant ne livre', async () => {
    stubGateway({ '/catalog/restaurants': Response.json([]) })
    renderRestaurants()

    expect(await screen.findByText("Aucun restaurant ne livre pour l'instant.")).toBeInTheDocument()
  })

  it('montre la panne de Catalog, puis la liste après un nouvel essai', async () => {
    stubGateway({
      '/catalog/restaurants': [
        Response.json({ title: 'Service Unavailable' }, { status: 503 }),
        Response.json([lille]),
      ],
    })
    renderRestaurants()

    expect(await screen.findByRole('alert')).toHaveTextContent('momentanément indisponible')
    await userEvent.click(screen.getByRole('button', { name: 'Réessayer' }))

    expect(await screen.findByRole('link', { name: 'Bella Pasta' })).toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })
})
