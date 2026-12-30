import AxeBuilder from '@axe-core/playwright'
import { test as base, expect, type Page } from '@playwright/test'
import { advanceMission, sendPosition, waitForMission } from './courier.ts'

/**
 * Le parcours d'une cliente dans un vrai navigateur, contre le GoodFood installé (risque APP-7 de docs/test-strategy.md).
 * Le journal de la CD est public. Quand un appel de Playwright échoue, il y écrit la valeur donnée à fill() et les adresses
 * traversées : pendant la connexion, ce serait le mot de passe et le code de connexion. D'où evaluate() et expectPath().
 */

const pathOf = (page: Page) => new URL(page.url()).pathname

/** À attendre en premier après Keycloak : page.url() n'écrit rien dans le journal, un expect sur la page si. */
const expectPath = (page: Page, path: string) =>
  expect.poll(() => pathOf(page), { message: 'page où ramène la connexion' }).toBe(path)

/** Chaque test doit finir sans erreur JavaScript ni message dans la console, et sans avoir appelé une autre adresse. */
const test = base.extend({
  page: async ({ page, baseURL }, runTest) => {
    const consoleMessages: string[] = []
    const calledOrigins = new Set<string>()
    page.on('console', (message) => {
      const writtenByKeycloak = pathOf(page).startsWith('/realms/')
      if (['error', 'warning'].includes(message.type()) && !writtenByKeycloak) {
        consoleMessages.push(message.text())
      }
    })
    page.on('pageerror', (error) => consoleMessages.push(error.message))
    page.on('request', (request) => calledOrigins.add(new URL(request.url()).origin))

    await runTest(page)

    expect(consoleMessages, 'console du navigateur').toEqual([])
    expect([...calledOrigins], 'adresses appelées').toEqual([baseURL])
  },
})

async function expectAccessiblePage(page: Page, title: string) {
  await expect(page.getByRole('heading', { name: title, level: 1 })).toBeVisible()
  // Le titre s'affiche avant les données : axe contrôlerait une page encore vide.
  await expect(page.locator('.loading')).toHaveCount(0)
  const { violations } = await new AxeBuilder({ page }).analyze()
  expect(violations.map((violation) => violation.id), `accessibilité de « ${title} »`).toEqual([])
}

async function signIn(page: Page) {
  await page.goto('/')
  await expectAccessiblePage(page, 'Connexion')
  await page.getByRole('button', { name: 'Se connecter' }).click()
  await page.locator('#username').fill('demo-client')
  await page.locator('#password').evaluate((field: HTMLInputElement, password) => {
    field.value = password
  }, process.env.DEMO_PASSWORD ?? '')
  await page.locator('[type=submit]').click()
  await expectPath(page, '/')
  await expectAccessiblePage(page, 'Restaurants')
}

async function openFirstRestaurant(page: Page): Promise<string> {
  const restaurantLink = page.getByRole('main').getByRole('listitem').getByRole('link').first()
  const restaurantName = await restaurantLink.innerText()
  await restaurantLink.click()
  await expectAccessiblePage(page, restaurantName)
  return restaurantName
}

const PAYMENT_LIMIT_EUROS = Number(process.env.PAYMENT_MOCK_LIMIT_EUROS)

/** Un plat que le simulateur de paiement accepte seul, le plus cher possible : quelques parts suffisent pour un refus. */
async function findPayableDish(page: Page) {
  const dishes = page.getByRole('listitem').filter({ has: page.getByRole('button', { name: /^Ajouter/ }) })
  const displayedPrices = await dishes.locator('.price').allInnerTexts()
  const prices = displayedPrices.map((price) => Number.parseFloat(price.replace(',', '.')))
  const price = Math.max(...prices.filter((displayedPrice) => displayedPrice <= PAYMENT_LIMIT_EUROS))
  expect(price, `prix du plat, à ${PAYMENT_LIMIT_EUROS} € au plus`).toBeGreaterThan(Number(process.env.PRICE_FLOOR_EUROS))
  return { price, addButton: dishes.nth(prices.indexOf(price)).getByRole('button') }
}

async function openCheckout(page: Page) {
  await page.getByRole('link', { name: 'Voir le panier' }).click()
  await expectAccessiblePage(page, 'Panier')
  await page.getByRole('link', { name: 'Valider le panier' }).click()
  await expectAccessiblePage(page, 'Adresse de livraison')
  await page.getByLabel('Rue et numéro').fill('8 place du Théâtre')
  await page.getByLabel('Code postal').fill('59800')
  await page.getByLabel('Ville').fill('Lille')
}

const orderButton = (page: Page) => page.getByRole('button', { name: /^Commander pour/ })

/** La page de suivi relit la commande seule : la phrase doit changer sans la recharger. */
const expectProgress = (page: Page, message: string) => expect(page.getByRole('status')).toContainText(message)

test('commander, puis suivre la commande jusqu’à « Livrée »', { tag: '@safari' }, async ({ page }) => {
  let sentOrders = 0
  const trackingRequests: string[] = []
  page.on('request', (request) => {
    const { pathname } = new URL(request.url())
    if (request.method() === 'POST' && pathname === '/orders') sentOrders += 1
    if (pathname.startsWith('/delivery/deliveries/by-order/')) trackingRequests.push(pathname)
  })
  await signIn(page)
  const restaurantName = await openFirstRestaurant(page)
  const { addButton } = await findPayableDish(page)
  await addButton.click()
  await openCheckout(page)

  await orderButton(page).dblclick()

  await expectProgress(page, 'Votre commande attend un livreur.')
  await expectAccessiblePage(page, 'Votre commande attend un livreur.')
  await expect(page.getByText(restaurantName)).toBeVisible()
  const orderPath = pathOf(page)
  const orderId = orderPath.replace('/commandes/', '')
  const missionId = await waitForMission(orderId)
  await advanceMission(missionId, 'accept')
  await advanceMission(missionId, 'pickup')
  await expectProgress(page, 'Un livreur apporte votre commande.')
  await sendPosition(missionId)
  await expect(page.getByText('En direct')).toBeVisible()
  await expect(page.getByRole('img', { name: /^Carte : le livreur/ })).toBeVisible()
  await expectAccessiblePage(page, 'Un livreur apporte votre commande.')
  await advanceMission(missionId, 'complete')
  await expectProgress(page, 'Votre commande a été livrée.')
  await expectAccessiblePage(page, 'Bon appétit !')
  expect(sentOrders, 'commandes envoyées par le double clic').toBe(1)
  // Le site relit l'état quand le flux se coupe : d'autres appels diraient que la position n'est pas venue par le flux.
  const trackingPath = `/delivery/deliveries/by-order/${orderId}`
  expect(trackingRequests, 'suivi du livreur par un seul flux').toEqual([trackingPath, `${trackingPath}/stream`])

  await page.getByRole('link', { name: 'Mes commandes' }).click()
  await expectAccessiblePage(page, 'Mes commandes')
  await expect(page.locator(`main a[href="${orderPath}"]`)).toBeVisible()
  await page.getByRole('button', { name: 'Mon compte' }).click()
  await expect(page.getByRole('button', { name: 'Se déconnecter' })).toBeVisible()
})

test('retrouver sa page après un rechargement, sans retaper le mot de passe', async ({ page }) => {
  await signIn(page)
  const restaurantName = await openFirstRestaurant(page)
  const restaurantPath = pathOf(page)

  await page.reload()
  await page.getByRole('button', { name: 'Se connecter' }).click()

  await expectPath(page, restaurantPath)
  await expect(page.getByRole('heading', { name: restaurantName, level: 1 })).toBeVisible()
})

test('voir la commande annulée quand le paiement est refusé', async ({ page }) => {
  await signIn(page)
  await openFirstRestaurant(page)
  const { price, addButton } = await findPayableDish(page)
  const refusedQuantity = Math.floor(PAYMENT_LIMIT_EUROS / price) + 1
  await addButton.click({ clickCount: refusedQuantity })
  await openCheckout(page)

  await orderButton(page).click()

  await expectProgress(page, 'Votre commande a été annulée')
  await expectAccessiblePage(page, 'Votre commande a été annulée')
})
