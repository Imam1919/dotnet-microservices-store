import { useSyncExternalStore } from 'react';

// A value that components can watch and that survives a page reload.
export function createStore<T>(storage: Storage, key: string, initial: T) {
  let value = read();
  const listeners = new Set<() => void>();

  function read(): T {
    try {
      const saved = storage.getItem(key);
      return saved ? (JSON.parse(saved) as T) : initial;
    } catch {
      return initial; // damaged or blocked storage must not break the shop
    }
  }

  function set(next: T) {
    value = next;
    try {
      storage.setItem(key, JSON.stringify(next));
    } catch {
      // Still works until the page is closed.
    }
    listeners.forEach((listener) => listener());
  }

  function subscribe(listener: () => void) {
    listeners.add(listener);
    return () => listeners.delete(listener);
  }

  const get = () => value;
  return { get, set, use: () => useSyncExternalStore(subscribe, get) };
}
