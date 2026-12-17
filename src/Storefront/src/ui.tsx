import type { OrderStatus } from './api';

export const ErrorMessage = ({ error }: { error: Error | null }) =>
  error && (
    <p className="error" role="alert">
      {error.message}
    </p>
  );

const statusText: Record<OrderStatus, string> = {
  Pending: 'Checking stock',
  StockReserved: 'Taking payment',
  Confirmed: 'Confirmed',
  Cancelled: 'Cancelled',
};

export const Status = ({ status }: { status: OrderStatus }) => (
  <span className={`status ${status.toLowerCase()}`}>{statusText[status]}</span>
);

interface PagerProps {
  page: number;
  pageSize: number;
  totalCount: number;
  onChange: (page: number) => void;
}

export function Pager({ page, pageSize, totalCount, onChange }: PagerProps) {
  const last = Math.ceil(totalCount / pageSize);
  if (last <= 1) return null;
  return (
    <nav className="pager" aria-label="Pages">
      <button type="button" disabled={page <= 1} onClick={() => onChange(page - 1)}>
        Previous
      </button>
      <span>
        Page {page} of {last}
      </span>
      <button type="button" disabled={page >= last} onClick={() => onChange(page + 1)}>
        Next
      </button>
    </nav>
  );
}

interface QuantityProps {
  label: string;
  value: number;
  max: number;
  onChange: (value: number) => void;
}

export const Quantity = ({ label, value, max, onChange }: QuantityProps) => (
  <div className="quantity" role="group" aria-label={`Quantity of ${label}`}>
    <button type="button" aria-label={`One less ${label}`} onClick={() => onChange(value - 1)}>
      −
    </button>
    <output>{value}</output>
    <button type="button" aria-label={`One more ${label}`} disabled={value >= max} onClick={() => onChange(value + 1)}>
      +
    </button>
  </div>
);
