import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { CART_STORAGE_KEY, CartQuote } from './cart-model';
import { CartStore } from './cart-store';

const line = { variantId: 'eeec7b3c-7677-4144-8e59-879706f56433', quantity: 2 };
const quote: CartQuote = {
  lines: [
    {
      ...line,
      status: 'ok',
      brand: 'Dior',
      slugAz: 'sauvage',
      slugEn: 'sauvage',
      nameAz: 'Sauvage',
      nameEn: 'Sauvage',
      imageKey: null,
      volume: null,
      colorAz: null,
      colorEn: null,
      colorCode: null,
      price: 100,
      salePrice: 80,
      discountPercent: 20,
      lineTotal: 160,
    },
  ],
  subtotal: 200,
  total: 160,
  savings: 40,
};

describe('Cart checkout', () => {
  let cart: CartStore;
  let http: HttpTestingController;

  const answer = (path: string, body: object, status = 200) => {
    const request = http.expectOne((r) => r.url.endsWith(path));
    request.flush(body, { status, statusText: String(status) });
    return request.request.body;
  };
  const check = async (next = quote) => {
    await vi.advanceTimersByTimeAsync(200);
    answer('/cart/validate', next);
  };
  const checkout = async (phone = '', next = quote) => {
    cart.checkout('az', phone);
    await vi.advanceTimersByTimeAsync(0);
    answer('/cart/validate', next);
    answer('/settings', { whatsappNumber: '994700000000', currencyCode: 'AZN' });
  };
  const message = (url: string | null | undefined) => new URL(url!).searchParams.get('text')!;

  beforeEach(async () => {
    vi.useFakeTimers();
    localStorage.clear();
    localStorage.setItem(CART_STORAGE_KEY, JSON.stringify([line]));
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    cart = TestBed.inject(CartStore);
    http = TestBed.inject(HttpTestingController);
    cart.show();
    await check();
  });

  afterEach(() => {
    http.verify();
    vi.useRealTimers();
  });

  it('empties the cart after an order with a phone number', async () => {
    await checkout('050 123 45 67');
    expect(answer('/orders', { number: 1042 })).toEqual({
      clientKey: expect.any(String),
      lines: [line],
      phone: '+994501234567',
      language: 'az',
      expectedTotal: 160,
    });
    expect(cart.placed()).toMatchObject({ number: 1042, hasPhone: true });
    expect(message(cart.placed()?.whatsappUrl)).toMatch(/^Salam, Best Secret! Sifariş №1042:/);
    expect(cart.lines()).toEqual([]);
    expect(cart.busy()).toBe(false);
  });

  it('keeps the cart without a phone number and repeats the same key', async () => {
    await checkout();
    const first = answer('/orders', { number: 1042 });
    expect(first.phone).toBeNull();
    expect(cart.placed()?.hasPhone).toBe(false);
    expect(cart.lines()).toEqual([line]);

    cart.backToCart();
    expect(cart.placed()).toBeNull();
    await check();
    await checkout('0501234567');
    expect(answer('/orders', { number: 1042 }).clientKey).toBe(first.clientKey);
  });

  it('asks for a valid phone number before sending anything', () => {
    cart.checkout('az', '123');
    expect(cart.problem()).toBe('phone');
  });

  it('shows a changed price instead of ordering', async () => {
    const changed = { ...quote.lines[0], salePrice: 90, lineTotal: 180 };
    await checkout('', { ...quote, lines: [changed], total: 180, savings: 20 });
    http.expectNone((r) => r.url.endsWith('/orders'));
    expect(cart.changes()).toHaveLength(1);
    expect(cart.placed()).toBeNull();
  });

  it.each([429, 500])(
    'offers WhatsApp without a number when saving fails with %i',
    async (status) => {
      await checkout('0501234567');
      answer('/orders', {}, status);
      expect(cart.problem()).toBe('order');
      expect(message(cart.fallbackUrl())).toMatch(/^Salam, Best Secret! Sifarişim:/);
      expect(cart.lines()).toEqual([line]);
      expect(cart.canOrder()).toBe(true);
    },
  );

  it('checks again with a new key after a conflict, but only once', async () => {
    await checkout();
    const first = answer('/orders', {}, 409);
    await vi.advanceTimersByTimeAsync(0);
    answer('/cart/validate', quote);
    answer('/settings', { whatsappNumber: '994700000000', currencyCode: 'AZN' });
    expect(answer('/orders', {}, 409).clientKey).not.toBe(first.clientKey);
    expect(cart.problem()).toBe('order');
  });

  it('keeps the result of an order when the drawer is closed meanwhile', async () => {
    await checkout('0501234567');
    cart.close();
    answer('/orders', { number: 1042 });
    expect(cart.placed()?.number).toBe(1042);
    expect(cart.lines()).toEqual([]);
  });
});
