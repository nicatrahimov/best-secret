import { CartLine } from './cart-model';

export const ORDER_STORAGE_KEY = 'bestsecret.order.v1';
const lifetime = 24 * 60 * 60 * 1000;

export interface OrderKey {
  key: string;
  cart: string;
  createdAt: number;
}

/** Repeats the saved key for the same cart and total, so sending it again does not create a second order. */
export function orderKey(
  saved: string | null,
  lines: CartLine[],
  total: number,
  now: number,
  newKey: () => string,
): OrderKey {
  const cart = JSON.stringify([total, lines.map((line) => [line.variantId, line.quantity])]);
  try {
    const previous = JSON.parse(saved ?? 'null') as Partial<OrderKey> | null;
    const age = now - (previous?.createdAt ?? NaN);
    if (typeof previous?.key === 'string' && previous.cart === cart && age >= 0 && age < lifetime)
      return previous as OrderKey;
  } catch {
    // A damaged value is replaced.
  }
  return { key: newKey(), cart, createdAt: now };
}
