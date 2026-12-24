import { createContext, useContext } from 'react'
import type { Cart, CartItem, CartRestaurant } from './cart'

export interface CartContextValue {
  cart: Cart | null
  add: (restaurant: CartRestaurant, item: CartItem) => void
  changeQuantity: (menuItemId: string, quantity: number) => void
  clear: () => void
}

export const CartContext = createContext<CartContextValue | null>(null)

export function useCart(): CartContextValue {
  const value = useContext(CartContext)
  if (!value) {
    throw new Error('useCart doit être appelé sous <CartProvider>.')
  }
  return value
}
