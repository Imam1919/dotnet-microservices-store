import { type Cart, withQuantity } from './cart-logic';
import { createStore } from './store';

const store = createStore<Cart>(localStorage, 'cart', {});

export const useCart = store.use;
export const clearCart = () => store.set({});
export const setQuantity = (productId: number, quantity: number) =>
  store.set(withQuantity(store.get(), productId, quantity));
export const addToCart = (productId: number) => setQuantity(productId, (store.get()[productId] ?? 0) + 1);
