import { DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  signal,
} from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';
import { finalize, timer } from 'rxjs';
import { AdminApi } from './admin-api';

@Component({
  selector: 'bs-admin-notification-center',
  imports: [DatePipe, RouterLink, TranslocoPipe],
  templateUrl: './admin-notification-center.html',
  styleUrl: './admin-notification-center.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminNotificationCenter {
  private readonly api = inject(AdminApi);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly marking = signal(false);
  protected readonly markFailed = signal(false);
  protected readonly items = rxResource({ stream: () => this.api.notifications() });
  protected readonly unread = computed(() =>
    this.items.hasValue() ? this.items.value().filter((item) => !item.isRead) : [],
  );

  constructor() {
    timer(10000, 10000)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        if (!this.marking()) this.items.reload();
      });
  }

  protected markRead() {
    if (this.marking() || !this.unread().length) return;
    this.marking.set(true);
    this.markFailed.set(false);
    this.api
      .markNotificationsRead(this.unread().map((item) => item.id))
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.marking.set(false)),
      )
      .subscribe({ next: () => this.items.reload(), error: () => this.markFailed.set(true) });
  }
}
