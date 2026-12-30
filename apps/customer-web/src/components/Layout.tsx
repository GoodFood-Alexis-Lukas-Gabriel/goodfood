import { Link, NavLink, Outlet, useLocation } from 'react-router'
import { useAuth } from '../auth/authContext'
import { itemCount } from '../cart/cart'
import { useCart } from '../cart/cartContext'
import { formatItemCount } from '../format'
import { ProfileMenu } from './ProfileMenu'
import logo from './logo.svg'

function Logo() {
  return (
    <Link to="/" className="logo" aria-label="Good Food, accueil">
      <img src={logo} alt="" width="106" height="42" />
    </Link>
  )
}

/** En-tête commun à toutes les pages : logo, navigation, panier, menu de profil. */
export function Layout() {
  const { customer, logout } = useAuth()
  const { cart, clear } = useCart()
  const { pathname } = useLocation()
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
              Panier <span className="badge" aria-label={formatItemCount(count)}>{count}</span>
            </NavLink>
          </nav>
        )}
        {/* `key` : un menu neuf, donc fermé, à chaque page. Au clavier, on peut suivre un lien en le laissant ouvert. */}
        {customer && <ProfileMenu key={pathname} name={customer.displayName} onSignOut={signOut} />}
      </header>
      <main id="contenu" className="page">
        <Outlet />
      </main>
    </>
  )
}
