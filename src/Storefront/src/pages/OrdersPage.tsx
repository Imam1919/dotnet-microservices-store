import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { Link } from 'react-router';
import { api } from '../api';
import { formatDate, formatMoney, orderNumber } from '../format';
import { ErrorMessage, Pager, Status } from '../ui';

export function OrdersPage() {
  const [page, setPage] = useState(1);
  const { data, error, isPending } = useQuery({
    queryKey: ['orders', 'list', page],
    queryFn: () => api.orders(page),
    placeholderData: keepPreviousData,
  });

  if (data?.totalCount === 0) {
    return (
      <section className="empty">
        <h1>No orders yet</h1>
        <p>Your orders will show up here after you place one.</p>
        <Link className="button" to="/">
          See products
        </Link>
      </section>
    );
  }

  return (
    <>
      <div className="page-head">
        <h1>Your orders</h1>
      </div>
      <ErrorMessage error={error} />
      {isPending && <p className="muted">Loading orders…</p>}
      <ul className="orders">
        {data?.items.map((order) => (
          <li key={order.id}>
            <Link to={`/orders/${order.id}`}>
              <span>
                <strong>{orderNumber(order.id)}</strong>
                <span className="muted">{formatDate(order.createdAt)}</span>
              </span>
              <Status status={order.status} />
              <span className="amount">{formatMoney(order.total)}</span>
            </Link>
          </li>
        ))}
      </ul>
      {data && <Pager {...data} onChange={setPage} />}
    </>
  );
}
