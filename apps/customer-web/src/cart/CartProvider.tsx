import { useCallback, useEffect, useMemo, useState, type ReactNode } from 'react'
import { addItem, setQuantity, type Cart, type CartItem, type CartRestaurant } from './cart'
import { CartContext } from './cartContext'

/** Le panier reste dans le navigateur : il survit à un rechargement. Il ne contient rien de sensible. */
const STORAGE_KEY = 'goodfood.cart'

function readSavedCart(): Cart | null {
  try {
    const saved = localStorage.getItem(STORAGE_KEY)
    return saved ? (JSON.parse(saved) as Cart) : null
  } catch {
    // Panier abîmé ou stockage refusé : on repart d'un panier vide.
    return null
  }
}

export function CartProvider({ children }: { children: ReactNode }) {
  const [cart, setCart] = useState<Cart | null>(readSavedCart)

  useEffect(() => {
    try {
      if (cart) {
        localStorage.setItem(STORAGE_KEY, JSON.stringify(cart))
      } else {
        localStorage.removeItem(STORAGE_KEY)
      }
    } catch {
      // Stockage plein ou refusé (navigation privée) : le panier reste valable jusqu'à la fermeture de l'onglet.
    }
  }, [cart])

  const add = useCallback(
    (restaurant: CartRestaurant, item: CartItem) => setCart((current) => addItem(current, restaurant, item)),
    [],
  )
  const changeQuantity = useCallback(
    (menuItemId: string, quantity: number) =>
      setCart((current) => (current ? setQuantity(current, menuItemId, quantity) : current)),
    [],
  )
  const clear = useCallback(() => setCart(null), [])

  const value = useMemo(() => ({ cart, add, changeQuantity, clear }), [cart, add, changeQuantity, clear])
  return <CartContext.Provider value={value}>{children}</CartContext.Provider>
}
