import assert from 'node:assert/strict';
import { test } from 'node:test';
import { pollInterval } from './order-polling.ts';

test('asks again while the order is not finished', () => {
  assert.equal(pollInterval(undefined), 10_000);
  assert.equal(pollInterval('Pending'), 10_000);
  assert.equal(pollInterval('StockReserved'), 10_000);
});

test('stops when the order is finished', () => {
  assert.equal(pollInterval('Confirmed'), false);
  assert.equal(pollInterval('Cancelled'), false);
});

test('keeps asking after a lost connection or a server problem', () => {
  assert.equal(pollInterval('Pending', 0), 10_000);
  assert.equal(pollInterval('Pending', 503), 10_000);
});

test('stops when the server says no', () => {
  assert.equal(pollInterval(undefined, 404), false);
  assert.equal(pollInterval('Pending', 401), false);
});
