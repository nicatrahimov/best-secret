import { describe, expect, it } from 'vitest';
import { orderKey } from './order-key';

describe('Order key', () => {
  const lines = [{ variantId: 'eeec7b3c-7677-4144-8e59-879706f56433', quantity: 2 }];
  const hour = 60 * 60 * 1000;
  const first = orderKey(null, lines, 160, 0, () => 'first');
  const repeat = (cart = lines, total = 160, now = hour, saved = JSON.stringify(first)) =>
    orderKey(saved, cart, total, now, () => 'second').key;

  it('is repeated for the same cart', () => expect(repeat()).toBe('first'));

  it('changes with the cart, its total or after a day', () => {
    expect(repeat([{ ...lines[0], quantity: 1 }])).toBe('second');
    expect(repeat(lines, 150)).toBe('second');
    expect(repeat(lines, 160, 24 * hour)).toBe('second');
  });

  it('replaces a damaged value', () => {
    for (const saved of ['{', 'null', '[]', '{"key":1}'])
      expect(repeat(lines, 160, hour, saved)).toBe('second');
  });
});
