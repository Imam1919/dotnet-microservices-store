import { useQueryClient } from '@tanstack/react-query';
import { type ReactNode, useEffect } from 'react';
import { Link, Navigate, NavLink, Route, Routes, useLocation } from 'react-router';
import { useCart } from './cart';
import { countItems } from './cart-logic';
import { AdminPage } from './pages/AdminPage';
import { CartPage } from './pages/CartPage';
import { LoginPage } from './pages/LoginPage';
import { OrderPage } from './pages/OrderPage';
import { OrdersPage } from './pages/OrdersPage';
import { ProductsPage } from './pages/ProductsPage';
import { isAdmin, setSession, useSession } from './session';
import { useLiveOrders } from './useLiveOrders';

export function App() {
  useLiveOrders();
  const session = useSession();
  const queryClient = useQueryClient();
  const userEmail = session?.email;

  // Never show one customer's orders to the next one who logs in on this computer.
  useEffect(() => () => queryClient.removeQueries({ queryKey: ['orders'] }), [userEmail, queryClient]);

  return (
    <>
      <a className="skip-link" href="#content">
        Skip to content
      </a>
      <Header />
      <main id="content">
        <Routes>
          <Route path="/" element={<ProductsPage />} />
          <Route path="/cart" element={<CartPage />} />
          <Route path="/login" element={<LoginPage />} />
          <Route path="/orders" element={<NeedsLogin><OrdersPage /></NeedsLogin>} />
          <Route path="/orders/:id" element={<NeedsLogin><OrderPage /></NeedsLogin>} />
          {/* Hiding the page is only for convenience. The server checks the role itself. */}
          <Route path="/admin" element={<NeedsLogin>{isAdmin(session) ? <AdminPage /> : <NotFound />}</NeedsLogin>} />
          <Route path="*" element={<NotFound />} />
        </Routes>
      </main>
    </>
  );
}

function Header() {
  const session = useSession();
  const cartCount = countItems(useCart());

  return (
    <header className="header">
      <Link className="brand" to="/">
        <svg viewBox="0 0 32 32" aria-hidden="true">
          <path d="M4 13 13 4h13a2 2 0 0 1 2 2v13l-9 9z" />
          <circle cx="22" cy="10" r="2.5" />
        </svg>
        Dotnet Store
      </Link>
      <nav aria-label="Main">
        <NavLink to="/" end>
          Products
        </NavLink>
        {session && <NavLink to="/orders">Orders</NavLink>}
        {isAdmin(session) && <NavLink to="/admin">Stock</NavLink>}
        <NavLink to="/cart">
          Cart{cartCount > 0 && <span className="badge" aria-label={`${cartCount} items`}>{cartCount}</span>}
        </NavLink>
        {session ? (
          <button type="button" className="link" title={session.email} onClick={() => setSession(null)}>
            Log out
          </button>
        ) : (
          <NavLink to="/login">Log in</NavLink>
        )}
      </nav>
    </header>
  );
}

function NeedsLogin({ children }: { children: ReactNode }) {
  const session = useSession();
  const { pathname } = useLocation();
  return session ? children : <Navigate to="/login" replace state={{ from: pathname }} />;
}

function NotFound() {
  return (
    <section className="empty">
      <h1>Page not found</h1>
      <p>This address does not lead anywhere.</p>
      <Link className="button" to="/">
        See products
      </Link>
    </section>
  );
}
