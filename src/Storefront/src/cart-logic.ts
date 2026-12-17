// Product id -> quantity. No names or prices: those are always read fresh from Catalog.
export type Cart = Record<string, number>;

export const MAX_QUANTITY = 100; // the same limit Orders checks

export function withQuantity(cart: Cart, productId: number, quantity: number): Cart {
  const next = { ...cart };
  if (quantity <= 0) {
    delete next[productId];
  } else {
    next[productId] = Math.min(quantity, MAX_QUANTITY);
  }
  return next;
}

export const countItems = (cart: Cart) => Object.values(cart).reduce((sum, quantity) => sum + quantity, 0);
