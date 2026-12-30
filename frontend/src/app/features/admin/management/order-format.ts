import { Injectable, computed, inject } from '@angular/core';
import { formatCartMoney } from '../../../core/cart/whatsapp-order';
import { AdminLanguage } from '../admin-language';

@Injectable({ providedIn: 'root' })
export class OrderFormat {
  private readonly language = inject(AdminLanguage);
  private readonly dates = computed(
    () =>
      // Browsers without Azerbaijani dates would print "2026 M12 30"; de-DE gives 30.12.2026, 14:41.
      new Intl.DateTimeFormat(this.language.active() === 'en' ? 'en-GB' : 'de-DE', {
        day: '2-digit',
        month: '2-digit',
        year: 'numeric',
        hour: '2-digit',
        minute: '2-digit',
        timeZone: 'Asia/Baku',
      }),
  );

  date(value: string) {
    return this.dates().format(new Date(value));
  }

  money(value: number, currency: string) {
    return formatCartMoney(value, this.language.active(), currency);
  }

  phone(value: string) {
    return value.replace(/^\+994(\d{2})(\d{3})(\d{2})(\d{2})$/, '+994 $1 $2 $3 $4');
  }
}
