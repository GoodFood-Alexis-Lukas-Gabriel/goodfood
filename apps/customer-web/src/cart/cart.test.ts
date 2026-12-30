import { describe, expect, it } from 'vitest'
import { addItem, belongsToAnotherRestaurant, cartTotal, itemCount, setQuantity } from './cart'

const bellaPasta = { id: 'r1', name: 'Bella Pasta' }
const sakura = { id: 'r2', name: 'Sakura Sushi' }
const bolognese = { id: 'm1', name: 'Spaghetti Bolognese', price: 12 }
const garlicBread = { id: 'm2', name: 'Garlic Bread', price: 5 }

describe('panier', () => {
  it('ajoute une part de plus quand le plat y est déjà', () => {
    const cart = addItem(addItem(null, bellaPasta, bolognese), bellaPasta, bolognese)

    expect(cart.lines).toEqual([{ menuItemId: 'm1', name: 'Spaghetti Bolognese', unitPrice: 12, quantity: 2 }])
    expect(itemCount(cart)).toBe(2)
  })

  it("repart d'un panier vide quand le plat vient d'un autre restaurant", () => {
    const pastaCart = addItem(null, bellaPasta, bolognese)

    expect(belongsToAnotherRestaurant(pastaCart, sakura.id)).toBe(true)
    const sushiCart = addItem(pastaCart, sakura, { id: 'm9', name: 'Maki', price: 6 })
    expect(sushiCart.restaurantId).toBe('r2')
    expect(sushiCart.lines.map((line) => line.menuItemId)).toEqual(['m9'])
  })

  it('garde sa clé de commande tant que des plats y restent, et en prend une autre ensuite', () => {
    const cart = addItem(null, bellaPasta, bolognese)
    const emptied = setQuantity(cart, 'm1', 0)

    expect(cart.orderKey).toMatch(/^[0-9a-f-]{36}$/)
    expect(addItem(cart, bellaPasta, garlicBread).orderKey).toBe(cart.orderKey)
    expect(setQuantity(cart, 'm1', 3).orderKey).toBe(cart.orderKey)
    expect(addItem(cart, sakura, bolognese).orderKey).not.toBe(cart.orderKey)
    expect(addItem(emptied, bellaPasta, bolognese).orderKey).not.toBe(cart.orderKey)
  })

  it('retire le plat quand sa quantité passe à 0', () => {
    const cart = addItem(addItem(null, bellaPasta, bolognese), bellaPasta, garlicBread)

    const withoutBread = setQuantity(cart, 'm2', 0)

    expect(withoutBread.lines.map((line) => line.menuItemId)).toEqual(['m1'])
  })

  it('calcule le total au centime près', () => {
    // En virgule flottante, 3 × 0,1 donne 0,30000000000000004 : Order refuserait ce total.
    const cart = setQuantity(addItem(null, bellaPasta, { id: 'm3', name: 'Grissini', price: 0.1 }), 'm3', 3)

    expect(cartTotal(cart)).toBe(0.3)
  })

  it("n'a ni article ni total quand il est vide", () => {
    expect(itemCount(null)).toBe(0)
    expect(cartTotal(null)).toBe(0)
    expect(belongsToAnotherRestaurant(null, 'r1')).toBe(false)
  })
})
