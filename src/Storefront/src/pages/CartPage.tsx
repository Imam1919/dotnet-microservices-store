import { useMutation, useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { Link, useNavigate } from 'react-router';
import { api } from '../api';
import { clearCart, setQuantity, useCart } from '../cart';
import { MAX_QUANTITY } from '../cart-logic';
import { formatMoney } from '../format';
import { useSession } from '../session';
import { ErrorMessage, Quantity } from '../ui';

// A real shop shows the payment company's card form here and gets a token from it.
const testCards = [
  { token: 'tok_success', label: 'Test card that is accepted' },
  { token: 'tok_declined', label: 'Test card that is declined' },
];

export function CartPage() {
  const cart = useCart();
  const ids = Object.keys(cart);
  const session = useSession();
  const navigate = useNavigate();
  const [card, setCard] = useState('tok_success');

  const { data, error, isPending } = useQuery({
    queryKey: ['products', 'cart', ids.join()],
    queryFn: () => api.productsByIds(ids),
    enabled: ids.length > 0,
  });

  const placeOrder = useMutation({
    mutationFn: () =>
      api.placeOrder(card, ids.map((id) => ({ productId: Number(id), quantity: cart[id]! }))),
    onSuccess: (order) => {
      clearCart();
      void navigate(`/orders/${order.id}`);
    },
  });

  if (ids.length === 0) {
    return (
      <section className="empty">
        <h1>Your cart is empty</h1>
        <p>Products you add will show up here.</p>
        <Link className="button" to="/">
          See products
        </Link>
      </section>
    );
  }

  const lines = ids.map((id) => ({
    id: Number(id),
    quantity: cart[id]!,
    product: data?.find((p) => p.id === Number(id)),
  }));
  const total = lines.reduce((sum, line) => sum + (line.product?.price ?? 0) * line.quantity, 0);
  const problem = lines.some((line) => !line.product || line.quantity > line.product.stock);

  return (
    <>
      <div className="page-head">
        <h1>Cart</h1>
      </div>
      <ErrorMessage error={error} />
      {isPending && <p className="muted">Loading your cart…</p>}
      {data && (
        <div className="cart">
          <ul className="lines">
            {lines.map(({ id, quantity, product }) => (
              <li key={id}>
                {product ? (
                  <>
                    <div>
                      <strong>{product.name}</strong>
                      <span className="muted">{formatMoney(product.price)} each</span>
                      {quantity > product.stock && (
                        <span className="error-text">
                          {product.stock === 0 ? 'Sold out. Remove it to continue.' : `Only ${product.stock} left.`}
                        </span>
                      )}
                    </div>
                    <Quantity
                      label={product.name}
                      value={quantity}
                      max={Math.min(product.stock, MAX_QUANTITY)}
                      onChange={(next) => setQuantity(id, next)}
                    />
                    <span className="amount">{formatMoney(product.price * quantity)}</span>
                  </>
                ) : (
                  <div>
                    <strong>This product is no longer sold</strong>
                  </div>
                )}
                <button
                  type="button"
                  className="link"
                  aria-label={`Remove ${product?.name ?? 'this product'}`}
                  onClick={() => setQuantity(id, 0)}
                >
                  Remove
                </button>
              </li>
            ))}
          </ul>

          <form
            className="panel"
            onSubmit={(e) => {
              e.preventDefault();
              placeOrder.mutate();
            }}
          >
            <p className="total">
              Total <strong>{formatMoney(total)}</strong>
            </p>
            <fieldset>
              <legend>Payment (no real money)</legend>
              {testCards.map(({ token, label }) => (
                <label key={token} className="choice">
                  <input
                    type="radio"
                    name="card"
                    value={token}
                    checked={card === token}
                    onChange={() => setCard(token)}
                  />
                  {label}
                </label>
              ))}
            </fieldset>
            <ErrorMessage error={placeOrder.error} />
            {session ? (
              <button className="button wide" disabled={problem || placeOrder.isPending}>
                {placeOrder.isPending ? 'Placing order…' : 'Place order'}
              </button>
            ) : (
              <Link className="button wide" to="/login" state={{ from: '/cart' }}>
                Log in to order
              </Link>
            )}
          </form>
        </div>
      )}
    </>
  );
}
