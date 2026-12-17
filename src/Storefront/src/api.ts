import { getSession, type Session, setSession } from './session';

export interface Product {
  id: number;
  name: string;
  description: string | null;
  price: number;
  stock: number;
}

export type OrderStatus = 'Pending' | 'StockReserved' | 'Confirmed' | 'Cancelled';

export interface OrderSummary {
  id: string;
  status: OrderStatus;
  createdAt: string;
  total: number;
}

export interface Order extends OrderSummary {
  customerEmail: string;
  cancelReason: string | null;
  items: { productId: number; productName: string; unitPrice: number; quantity: number }[];
}

export interface Page<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export class ApiError extends Error {
  constructor(
    readonly status: number,
    message: string,
  ) {
    super(message);
  }
}

const READ_TIMEOUT_MS = 5000;

async function request<T>(method: string, path: string, body?: unknown): Promise<T> {
  const session = getSession();
  let response: Response;
  try {
    response = await fetch(`/api${path}`, {
      method,
      headers: {
        ...(body !== undefined && { 'Content-Type': 'application/json' }),
        ...(session && { Authorization: `Bearer ${session.accessToken}` }),
      },
      body: body === undefined ? undefined : JSON.stringify(body),
      // Only for reading. Giving up on a new order would be wrong: it may have been placed,
      // and trying again would order twice.
      signal: method === 'GET' ? AbortSignal.timeout(READ_TIMEOUT_MS) : undefined,
    });
  } catch {
    throw new ApiError(0, 'The store is not answering. Please try again in a moment.');
  }

  const text = await response.text();
  if (response.ok) {
    return (text ? JSON.parse(text) : undefined) as T;
  }

  // The login ran out. Forget it, and the page shows the login form.
  if (response.status === 401 && session) {
    setSession(null);
    throw new ApiError(401, 'Your login has expired. Please log in again.');
  }

  throw new ApiError(response.status, readProblem(response.status, text));
}

// All our services describe errors in the same format (ProblemDetails).
function readProblem(status: number, text: string): string {
  if (status === 429) return 'Too many attempts. Wait a minute and try again.';
  if (status === 403) return 'Your account is not allowed to do this.';
  try {
    const problem = JSON.parse(text) as { detail?: string; errors?: Record<string, string[]> };
    const fieldErrors = Object.values(problem.errors ?? {}).flat();
    if (fieldErrors.length > 0) return fieldErrors.join(' ');
    if (problem.detail) return problem.detail;
  } catch {
    // Not JSON, for example when a service is restarting.
  }
  return 'Something went wrong. Please try again.';
}

export const api = {
  products: (search: string, page: number) =>
    request<Page<Product>>('GET', `/products?${new URLSearchParams({ search, page: String(page), pageSize: '24' })}`),
  productsByIds: (ids: string[]) =>
    request<Product[]>('GET', `/products/by-ids?${ids.map((id) => `ids=${id}`).join('&')}`),
  createProduct: (product: Omit<Product, 'id'>) => request<Product>('POST', '/products', product),
  adjustStock: (id: number, change: number) =>
    request<void>('POST', `/products/${id}/stock-adjustments`, { change }),

  placeOrder: (paymentToken: string, items: { productId: number; quantity: number }[]) =>
    request<Order>('POST', '/orders', { paymentToken, items }),
  orders: (page: number) => request<Page<OrderSummary>>('GET', `/orders?page=${page}&pageSize=20`),
  order: (id: string) => request<Order>('GET', `/orders/${encodeURIComponent(id)}`),

  register: (email: string, password: string) => request<void>('POST', '/auth/register', { email, password }),
  login: (email: string, password: string) => request<Session>('POST', '/auth/login', { email, password }),
};
