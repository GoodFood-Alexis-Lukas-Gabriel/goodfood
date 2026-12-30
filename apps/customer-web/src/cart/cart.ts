/**
 * Le panier : les plats d'un seul restaurant, car Order crée une commande par restaurant.
 * Chaque fonction rend un nouveau panier, sans changer celui qu'elle reçoit.
 */
export interface CartLine {
  menuItemId: string
  name: string
  unitPrice: number
  quantity: number
}

export interface Cart {
  /**
   * Clé d'idempotence de la commande, tirée avec le panier et perdue avec lui. Order ne crée qu'une commande par clé :
   * un panier renvoyé après une réponse perdue, même depuis une page rechargée, ne donne pas de seconde commande.
   */
  orderKey: string
  restaurantId: string
  restaurantName: string
  lines: CartLine[]
}

export interface CartRestaurant {
  id: string
  name: string
}

export interface CartItem {
  id: string
  name: string
  price: number
}

export function isEmpty(cart: Cart | null): cart is null {
  return cart === null || cart.lines.length === 0
}

/** Vrai quand ajouter un plat de ce restaurant viderait le panier d'un autre. */
export function belongsToAnotherRestaurant(cart: Cart | null, restaurantId: string): boolean {
  return !isEmpty(cart) && cart.restaurantId !== restaurantId
}

/** Ajoute une part du plat. Un plat d'un autre restaurant remplace le panier : demander avant. */
export function addItem(cart: Cart | null, restaurant: CartRestaurant, item: CartItem): Cart {
  // Un panier vidé à la main ne se continue pas : le suivant prend une autre clé, donc donne une autre commande.
  const continuesCart = !isEmpty(cart) && cart.restaurantId === restaurant.id
  const lines = continuesCart ? cart.lines : []
  const existing = lines.find((line) => line.menuItemId === item.id)

  const newLines = existing
    ? lines.map((line) => (line === existing ? { ...line, quantity: line.quantity + 1 } : line))
    : [...lines, { menuItemId: item.id, name: item.name, unitPrice: item.price, quantity: 1 }]

  return {
    orderKey: continuesCart ? cart.orderKey : crypto.randomUUID(),
    restaurantId: restaurant.id,
    restaurantName: restaurant.name,
    lines: newLines,
  }
}

/** Change la quantité d'un plat ; à 0 ou moins, le plat sort du panier. */
export function setQuantity(cart: Cart, menuItemId: string, quantity: number): Cart {
  const lines =
    quantity <= 0
      ? cart.lines.filter((line) => line.menuItemId !== menuItemId)
      : cart.lines.map((line) => (line.menuItemId === menuItemId ? { ...line, quantity } : line))
  return { ...cart, lines }
}

export function itemCount(cart: Cart | null): number {
  return cart?.lines.reduce((count, line) => count + line.quantity, 0) ?? 0
}

/** Les calculs se font en centimes : en virgule flottante, 0,1 + 0,2 ne fait pas 0,3. */
function lineCents(line: CartLine): number {
  return Math.round(line.unitPrice * 100) * line.quantity
}

export function lineTotal(line: CartLine): number {
  return lineCents(line) / 100
}

/** Total du panier, en euros : Order le compare au sien (expectedTotal) et refuse s'il diffère. */
export function cartTotal(cart: Cart | null): number {
  const totalCents = cart?.lines.reduce((sum, line) => sum + lineCents(line), 0) ?? 0
  return totalCents / 100
}
