import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { rxResource, toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';
import { map } from 'rxjs';
import { collectionPath } from '../../../core/catalog-query';
import { AdminApi } from '../admin-api';
import { AdminLanguage } from '../admin-language';
import { AdminNewOrders } from '../admin-new-orders';
import { AdminOrderDetails, AdminOrderLine, OrderStatus, orderStatuses } from '../order-models';
import { AdminFeedback, AdminLoadState, AdminOperation } from './management-ui';
import { OrderFormat } from './order-format';

@Component({
  imports: [RouterLink, TranslocoPipe, AdminFeedback, AdminLoadState],
  providers: [AdminOperation],
  templateUrl: './admin-order.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminOrder {
  private readonly api = inject(AdminApi);
  private readonly newOrders = inject(AdminNewOrders);
  private readonly id = toSignal(
    inject(ActivatedRoute).paramMap.pipe(map((params) => params.get('id') ?? '')),
    { requireSync: true },
  );
  protected readonly language = inject(AdminLanguage);
  protected readonly format = inject(OrderFormat);
  protected readonly operation = inject(AdminOperation);
  protected readonly statuses = orderStatuses;
  protected readonly order = rxResource({
    params: () => this.id(),
    stream: ({ params }) => this.api.order(params),
  });

  protected setStatus(order: AdminOrderDetails, status: OrderStatus) {
    if (order.status === status) return;
    this.operation.run(this.api.setOrderStatus(order.id, status), () => {
      this.order.reload();
      this.newOrders.refresh();
    });
  }

  protected details(line: AdminOrderLine) {
    const color = this.language.active() === 'en' ? line.colorEn : line.colorAz;
    return [line.brand, line.volume, color, line.colorCode].filter(Boolean).join(' · ');
  }

  protected productPath(line: AdminOrderLine) {
    const language = this.language.active();
    return collectionPath('product', language, language === 'en' ? line.slugEn : line.slugAz);
  }
}
