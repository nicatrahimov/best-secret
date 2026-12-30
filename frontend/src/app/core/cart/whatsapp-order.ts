import { collectionPath, Language } from '../catalog-query';
import { CartQuote, cartLineName } from './cart-model';

const copy = {
  az: {
    greeting: 'Salam, Best Secret! ',
    mine: 'Sifarişim:',
    order: 'Sifariş',
    total: 'Cəmi',
    savings: 'qənaət',
  },
  en: {
    greeting: 'Hello, Best Secret! ',
    mine: 'My order:',
    order: 'Order',
    total: 'Total',
    savings: 'saved',
  },
};

export function formatCartMoney(amount: number, language: Language, currency = 'AZN') {
  const locale = language === 'az' ? 'az-AZ' : 'en-AZ';
  return (
    new Intl.NumberFormat(locale, { maximumFractionDigits: 2 }).format(amount) + ' ' + currency
  );
}

export function whatsappOrderUrl(
  quote: CartQuote,
  phone: string,
  language: Language,
  origin: string,
  currency = 'AZN',
  number: number | null = null,
) {
  if (!/^\d{8,15}$/.test(phone)) return null;
  const items = quote.lines.filter((line) => line.status === 'ok');
  if (!items.length || items.some((line) => line.price === null || !cartLineName(line, language)))
    return null;

  const words = copy[language];
  const money = (value: number) => formatCartMoney(value, language, currency);
  const entries = items.map((line, i) => {
    const name = cartLineName(line, language);
    const title =
      line.brand && name && !name.toLowerCase().startsWith(line.brand.toLowerCase())
        ? line.brand + ' ' + name
        : name;
    const shade = language === 'en' ? line.colorEn : line.colorAz;
    const color = [shade, line.colorCode].filter(Boolean).join(' · ');
    const slug = (language === 'en' ? line.slugEn : line.slugAz) ?? line.slugAz ?? line.slugEn;
    const details = [title, line.volume, color].filter(Boolean).join(', ');
    const sum = line.quantity > 1 ? ' = ' + money(line.lineTotal) : '';
    const discount = line.salePrice === null ? '' : ` (−${line.discountPercent}%)`;
    return [
      `${i + 1}. ${details}`,
      `${line.quantity} × ${money(line.salePrice ?? line.price ?? 0)}${sum}${discount}`,
      ...(slug ? [new URL(collectionPath('product', language, slug), origin).href] : []),
    ].join('\n');
  });

  const savings = quote.savings > 0 ? ` (${words.savings}: ${money(quote.savings)})` : '';
  const total = `${words.total}: ${money(quote.total)}${savings}`;
  const greeting = words.greeting + (number === null ? words.mine : `${words.order} №${number}:`);
  const message = [greeting, ...entries, total].join('\n\n');
  return 'https://wa.me/' + phone + '?text=' + encodeURIComponent(message);
}
