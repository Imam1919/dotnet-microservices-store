import { createStore } from './store';

export interface Session {
  accessToken: string;
  expiresAt: string;
  email: string;
  roles: string[];
}

// sessionStorage: the login ends when the tab is closed.
const store = createStore<Session | null>(sessionStorage, 'session', null);

export const getSession = store.get;
export const setSession = store.set;
export const useSession = store.use;

export const isAdmin = (session: Session | null) => session?.roles.includes('admin') ?? false;
