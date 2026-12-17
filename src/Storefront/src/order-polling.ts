import type { OrderStatus } from './api';

const POLL_MS = 10_000;

// How long to wait before asking for the order again, or false to stop.
export function pollInterval(status?: OrderStatus, errorStatus?: number): number | false {
  if (status === 'Confirmed' || status === 'Cancelled') return false;

  // The server said no (404, 403...), and asking again will not change that. Other problems,
  // such as a lost connection (status 0) or a restarting service, pass, so keep asking.
  if (errorStatus !== undefined && errorStatus >= 400 && errorStatus < 500) return false;

  return POLL_MS;
}
