import { Link, NavLink, Outlet } from 'react-router'
import { useAuth } from '../auth/authContext'
import { itemCount } from '../cart/cart'
import { useCart } from '../cart/cartContext'

function Logo() {
  return (
    <Link to="/" className="logo" aria-label="Good Food, accueil">
      <img src="/favicon.svg" alt="" width="36" height="36" />
      <span>
        GOOD
        <br />
        FOOD
      </span>
    </Link>
  )
}

/** En-tête commun à toutes les pages : logo, navigation, panier, personne connectée. */
export function Layout() {
  const { customer, logout } = useAuth()
  const { cart, clear } = useCart()
  const count = itemCount(cart)

  // Le panier appartient à la personne : il part avec elle, pour que la suivante ne le trouve pas.
  const signOut = () => {
    clear()
    void logout()
  }

  return (
    <>
      <a href="#contenu" className="skip-link">
        Aller au contenu
      </a>
      <header className="site-header">
        <Logo />
        {customer && (
          <nav aria-label="Navigation principale">
            <NavLink to="/" end>
              Restaurants
            </NavLink>
            <NavLink to="/commandes">Mes commandes</NavLink>
            <NavLink to="/panier" className="cart-link">
              Panier <span className="badge" aria-label={`${count} article${count > 1 ? 's' : ''}`}>{count}</span>
            </NavLink>
          </nav>
        )}
        {customer && (
          <div className="account">
            <span>{customer.displayName}</span>
            <button type="button" className="link-button" onClick={signOut}>
              Se déconnecter
            </button>
          </div>
        )}
      </header>
      <main id="contenu" className="page">
        <Outlet />
      </main>
    </>
  )
}
