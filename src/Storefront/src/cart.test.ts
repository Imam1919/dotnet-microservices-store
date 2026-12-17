// Runs with Node itself (npm test), without a test library.
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { countItems, MAX_QUANTITY, withQuantity } from './cart-logic.ts';

test('sets a quantity without changing the old cart', () => {
  const before = { 1: 2 };
  assert.deepEqual(withQuantity(before, 1, 5), { 1: 5 });
  assert.deepEqual(before, { 1: 2 });
});

test('removes a product at zero or below', () => {
  assert.deepEqual(withQuantity({ 1: 2, 2: 1 }, 1, 0), { 2: 1 });
  assert.deepEqual(withQuantity({ 1: 2 }, 1, -1), {});
});

test('stays within the limit of the API', () => {
  assert.deepEqual(withQuantity({}, 1, 5000), { 1: MAX_QUANTITY });
});

test('counts all items', () => {
  assert.equal(countItems({ 1: 2, 7: 3 }), 5);
});
