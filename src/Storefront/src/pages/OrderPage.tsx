import { useQuery } from '@tanstack/react-query';
import { Link, useParams } from 'react-router';
import { api, ApiError, type Order } from '../api';
import { formatDate, formatMoney, orderNumber } from '../format';
import { pollInterval } from '../order-polling';
import { ErrorMessage } from '../ui';

export function OrderPage() {
  const { id = '' } = useParams();
  const { data: order, error, isPending } = useQuery({
    queryKey: ['orders', id],
    queryFn: () => api.order(id),
    // Normally SignalR tells us about changes. This is the backup for when it cannot connect.
    refetchInterval: ({ state }) =>
      pollInterval(state.data?.status, state.error instanceof ApiError ? state.error.status : undefined),
  });

  if (error instanceof ApiError && error.status === 404) {
    return (
      <section className="empty">
        <h1>Order not found</h1>
        <p>It does not exist, or it belongs to another account.</p>
        <Link className="button" to="/orders">
          Your orders
        </Link>
      </section>
    );
  }
  if (isPending) return <p className="muted">Loading order…</p>;
  if (!order) return <ErrorMessage error={error} />;

  return (
    <article className="receipt">
      <header>
        <h1>Order {orderNumber(order.id)}</h1>
        <p className="muted">{formatDate(order.createdAt)}</p>
      </header>

      <Progress order={order} />

      <ul className="receipt-lines">
        {order.items.map((item) => (
          <li key={item.productId}>
            <span>
              {item.quantity} × {item.productName}
            </span>
            <span className="amount">{formatMoney(item.unitPrice * item.quantity)}</span>
          </li>
        ))}
      </ul>
      <p className="total">
        Total <strong>{formatMoney(order.total)}</strong>
      </p>
    </article>
  );
}

function Progress({ order }: { order: Order }) {
  const steps =
    order.status === 'Cancelled'
      ? [
          { text: 'Order received', state: 'done' },
          { text: 'Cancelled', state: 'failed', note: order.cancelReason },
        ]
      : [
          { text: 'Order received', state: 'done' },
          order.status === 'Pending'
            ? { text: 'Checking stock…', state: 'active' }
            : { text: 'Stock reserved', state: 'done' },
          order.status === 'Confirmed'
            ? { text: 'Paid and confirmed', state: 'done' }
            : order.status === 'StockReserved'
              ? { text: 'Taking payment…', state: 'active' }
              : { text: 'Payment', state: 'waiting' },
        ];

  return (
    <ol className="progress" aria-live="polite">
      {steps.map((step) => (
        <li key={step.text} className={step.state}>
          {step.text}
          {'note' in step && step.note && <span className="muted">{step.note}</span>}
        </li>
      ))}
    </ol>
  );
}
