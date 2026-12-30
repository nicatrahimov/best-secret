import { ChangeDetectionStrategy, Component, Injectable, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslocoPipe } from '@jsverse/transloco';
import { EMPTY, Subject, catchError, merge, switchMap, timer } from 'rxjs';
import { AdminApi } from './admin-api';

@Injectable({ providedIn: 'root' })
export class AdminNewOrders {
  private readonly api = inject(AdminApi);
  private readonly changed = new Subject<void>();
  private readonly value = signal(0);
  readonly count = this.value.asReadonly();
  /** Polls while subscribed; a failed check keeps the last count. */
  readonly updates = merge(timer(0, 10000), this.changed).pipe(
    switchMap(() => this.api.newOrderCount().pipe(catchError(() => EMPTY))),
  );

  refresh() {
    this.changed.next();
  }

  set(count: number) {
    this.value.set(count);
  }
}

@Component({
  selector: 'app-admin-new-orders',
  imports: [TranslocoPipe],
  template: `
    @if (orders.count(); as count) {
      <span class="admin-badge" aria-hidden="true">{{ count }}</span>
      <span class="sr-only">{{ 'admin.orders.newCount' | transloco: { count } }}</span>
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminNewOrdersBadge {
  protected readonly orders = inject(AdminNewOrders);

  constructor() {
    this.orders.updates.pipe(takeUntilDestroyed()).subscribe(({ count }) => this.orders.set(count));
  }
}
