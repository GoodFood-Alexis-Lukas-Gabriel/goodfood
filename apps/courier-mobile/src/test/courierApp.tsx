import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import axe from 'axe-core'
import { MemoryRouter } from 'react-router'
import { expect, vi } from 'vitest'
import { App } from '../App'
import { AuthProvider } from '../auth/AuthProvider'
import { signIn, stubGoodFood, type Reply } from './goodfood'

/** L'appli au démarrage, avant la connexion. Les extensions de Capacitor sont à remplacer dans chaque fichier de test. */
export const launchApp = ({ at = '/' } = {}) =>
  render(
    <MemoryRouter initialEntries={[at]}>
      <AuthProvider>
        <App />
      </AuthProvider>
    </MemoryRouter>,
  )

/** L'appli avec un livreur connecté, et GoodFood qui répond comme demandé. */
export async function openApp(routes: Record<string, Reply | Reply[]>, { at = '/' } = {}) {
  const goodfood = stubGoodFood(routes)
  launchApp({ at })
  await act(() => signIn())
  return goodfood
}

/** Un bouton ignore les appuis pendant sa première seconde (useHasSettled). */
export const letButtonSettle = () => act(() => void vi.advanceTimersByTime(1_000))
export const pressAtOnce = (name: string | RegExp) => userEvent.click(screen.getByRole('button', { name }))
export const press = (name: string | RegExp) => {
  letButtonSettle()
  return pressAtOnce(name)
}
export const heading = (name: string) => screen.findByRole('heading', { name })

// jsdom ne dessine pas la page : les contrastes se contrôlent dans un vrai navigateur.
export async function expectAccessible() {
  const { violations } = await axe.run(document.body, { rules: { 'color-contrast': { enabled: false } } })
  expect(violations.map(({ id, nodes }) => `${id} : ${nodes.map(({ html }) => html).join(' ')}`)).toEqual([])
}
