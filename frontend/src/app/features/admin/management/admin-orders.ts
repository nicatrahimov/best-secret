import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  untracked,
} from '@angular/core';
import { rxResource, toSignal } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';
import { AdminApi } from '../admin-api';
import { AdminNewOrders } from '../admin-new-orders';
import { AdminOrderFilters, OrderStatus, orderStatuses } from '../order-models';
import { AdminLoadState } from './management-ui';
import { OrderFormat } from './order-format';

@Component({
  imports: [ReactiveFormsModule, RouterLink, TranslocoPipe, AdminLoadState],
  templateUrl: './admin-orders.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminOrders {
  private readonly api = inject(AdminApi);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly newOrders = inject(AdminNewOrders);
  private readonly query = toSignal(this.route.queryParamMap, { requireSync: true });
  // Filters live in the address, so going back from an order keeps them.
  private readonly filters = computed<AdminOrderFilters>(
    () => ({
      status: orderStatuses.find((status) => status === this.query().get('status')) ?? '',
      search: this.query().get('search') ?? '',
      page: Math.max(1, Math.trunc(Number(this.query().get('page'))) || 1),
    }),
    { equal: (a, b) => a.status === b.status && a.search === b.search && a.page === b.page },
  );
  protected readonly format = inject(OrderFormat);
  protected readonly statuses = orderStatuses;
  protected readonly orders = rxResource({
    params: () => this.filters(),
    stream: ({ params }) => this.api.orders(params),
  });
  protected readonly form = inject(NonNullableFormBuilder).group({
    status: '' as OrderStatus | '',
    search: '',
  });
  protected readonly pageCount = computed(() => {
    if (!this.orders.hasValue()) return 1;
    const page = this.orders.value();
    return Math.max(1, Math.ceil(page.totalCount / page.pageSize));
  });

  constructor() {
    effect(() => {
      const { status, search } = this.filters();
      this.form.setValue({ status, search });
    });
    effect(() => {
      this.newOrders.count();
      untracked(() => {
        if (!this.orders.isLoading()) this.orders.reload();
      });
    });
  }

  protected search() {
    const { status, search } = this.form.getRawValue();
    this.open(status, search.trim(), 1);
  }

  protected page(number: number) {
    const { status, search } = this.filters();
    this.open(status, search, number);
  }

  private open(status: string, search: string, page: number) {
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: {
        status: status || null,
        search: search || null,
        page: page > 1 ? page : null,
      },
    });
  }
}
