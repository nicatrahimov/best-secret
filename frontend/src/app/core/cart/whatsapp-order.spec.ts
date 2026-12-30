import { describe, expect, it } from 'vitest';
import { CartQuote, QuotedLine } from './cart-model';
import { formatCartMoney, whatsappOrderUrl } from './whatsapp-order';

const perfume: QuotedLine = {
  variantId: 'eeec7b3c-7677-4144-8e59-879706f56433',
  quantity: 2,
  status: 'ok',
  brand: 'Valentino',
  slugAz: 'roma-etir',
  slugEn: 'roma-perfume',
  nameAz: 'Roma Ətri',
  nameEn: 'Roma Perfume',
  imageKey: null,
  volume: '100 ml',
  colorAz: null,
  colorEn: null,
  colorCode: null,
  price: 250,
  salePrice: 199,
  discountPercent: 20,
  lineTotal: 398,
};
const unavailable: QuotedLine = {
  ...perfume,
  variantId: '9ea17084-5445-426f-ab8b-17d614ba07ca',
  status: 'outOfStock',
  nameAz: 'Stokda olmayan',
  nameEn: 'Unavailable',
  lineTotal: 0,
};
const quote: CartQuote = { lines: [unavailable, perfume], subtotal: 500, total: 398, savings: 102 };

describe('WhatsApp order', () => {
  const origin = 'https://bestsecret.az';
  const number = '994703408434';

  it('uses Azerbaijani text, canonical localized links and the confirmed API totals', () => {
    const url = new URL(whatsappOrderUrl(quote, number, 'az', origin)!);
    const text = url.searchParams.get('text')!;
    expect(url.origin + url.pathname).toBe('https://wa.me/' + number);
    expect(text).toBe(
      [
        'Salam, Best Secret! Sifarişim:',
        '',
        '1. Valentino Roma Ətri, 100 ml',
        '2 × 199 AZN = 398 AZN (−20%)',
        origin + '/mehsul/roma-etir',
        '',
        'Cəmi: 398 AZN (qənaət: 102 AZN)',
      ].join('\n'),
    );
  });

  it('uses the English path and includes an optional shade and code', () => {
    const shaded = {
      ...perfume,
      quantity: 1,
      volume: null,
      colorEn: 'Rose',
      colorCode: '03',
      salePrice: null,
      lineTotal: 250,
    };
    const text = new URL(
      whatsappOrderUrl(
        { lines: [shaded], subtotal: 250, total: 250, savings: 0 },
        number,
        'en',
        origin,
      )!,
    ).searchParams.get('text');
    expect(text).toBe(
      [
        'Hello, Best Secret! My order:',
        '',
        '1. Valentino Roma Perfume, Rose · 03',
        '1 × 250 AZN',
        origin + '/en/product/roma-perfume',
        '',
        'Total: 250 AZN',
      ].join('\n'),
    );
  });

  it('starts with the order number when the order is saved', () => {
    const firstLine = (language: 'az' | 'en') =>
      new URL(whatsappOrderUrl(quote, number, language, origin, 'AZN', 1042)!).searchParams
        .get('text')!
        .split('\n')[0];
    expect(firstLine('az')).toBe('Salam, Best Secret! Sifariş №1042:');
    expect(firstLine('en')).toBe('Hello, Best Secret! Order №1042:');
  });

  it('rejects empty and unavailable orders and invalid settings numbers', () => {
    expect(whatsappOrderUrl({ ...quote, lines: [unavailable] }, number, 'az', origin)).toBeNull();
    expect(whatsappOrderUrl({ ...quote, lines: [] }, number, 'en', origin)).toBeNull();
    expect(whatsappOrderUrl(quote, 'https://example.com', 'en', origin)).toBeNull();
  });

  it('formats fractional amounts in the selected language', () => {
    expect(formatCartMoney(19.5, 'az')).toBe('19,5 AZN');
    expect(formatCartMoney(19.5, 'en')).toBe('19.5 AZN');
  });
});
