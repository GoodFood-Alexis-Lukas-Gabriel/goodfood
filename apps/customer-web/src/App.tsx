import { Link, Route, Routes } from 'react-router'
import { RequireAuth } from './auth/RequireAuth'
import { CALLBACK_PATH } from './auth/userManager'
import { Layout } from './components/Layout'
import { CallbackPage } from './pages/CallbackPage'
import { CartPage } from './pages/CartPage'
import { CheckoutPage } from './pages/CheckoutPage'
import { LoginPage } from './pages/LoginPage'
import { MenuPage } from './pages/MenuPage'
import { OrderPage } from './pages/OrderPage'
import { OrdersPage } from './pages/OrdersPage'
import { RestaurantsPage } from './pages/RestaurantsPage'

function NotFoundPage() {
  return (
    <section>
      <h1>Page introuvable</h1>
      <Link to="/">Retour aux restaurants</Link>
    </section>
  )
}

/** Les pages du site. Toutes, sauf la connexion, exigent une personne connectée. */
export function App() {
  return (
    <Routes>
      <Route element={<Layout />}>
        <Route path="/connexion" element={<LoginPage />} />
        <Route path={CALLBACK_PATH} element={<CallbackPage />} />
        <Route element={<RequireAuth />}>
          <Route index element={<RestaurantsPage />} />
          <Route path="/restaurants/:restaurantId" element={<MenuPage />} />
          <Route path="/panier" element={<CartPage />} />
          <Route path="/commande" element={<CheckoutPage />} />
          <Route path="/commandes" element={<OrdersPage />} />
          <Route path="/commandes/:orderId" element={<OrderPage />} />
          <Route path="*" element={<NotFoundPage />} />
        </Route>
      </Route>
    </Routes>
  )
}
