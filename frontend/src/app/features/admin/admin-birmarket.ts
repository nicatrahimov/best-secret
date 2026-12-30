import { DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  output,
  signal,
} from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { TranslocoPipe } from '@jsverse/transloco';
import { EMPTY, catchError, exhaustMap, finalize, timer } from 'rxjs';
import { AdminApi, BirMarketStore, BirMarketSyncStatus } from './admin-api';

@Component({
  selector: 'bs-admin-birmarket',
  imports: [DatePipe, ReactiveFormsModule, TranslocoPipe],
  templateUrl: './admin-birmarket.html',
  styleUrl: './admin-birmarket.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminBirMarket {
  private readonly api = inject(AdminApi);
  private readonly destroyRef = inject(DestroyRef);
  private lastFinishedId: string | null = null;
  protected readonly status = signal<BirMarketSyncStatus | null>(null);
  protected readonly expanded = signal(false);
  protected readonly saving = signal(false);
  protected readonly starting = signal(false);
  protected readonly failed = signal(false);
  protected readonly pollingFailed = signal(false);
  protected readonly stores = rxResource({ stream: () => this.api.birMarketStores() });
  protected readonly warnings = rxResource({ stream: () => this.api.birMarketWarnings() });
  protected readonly failures = rxResource({ stream: () => this.api.birMarketFailures() });
  protected readonly visibleCount = signal(30);
  protected readonly failureCount = computed(() =>
    this.failures.hasValue() ? this.failures.value().length : 0,
  );
  protected readonly enabledCount = computed(() =>
    this.stores.hasValue() ? this.stores.value().filter((store) => store.isEnabled).length : 0,
  );
  protected readonly running = computed(
    () => this.starting() || ['queued', 'running'].includes(this.status()?.state ?? ''),
  );
  protected readonly form = inject(NonNullableFormBuilder).group({
    name: ['', [Validators.required, Validators.maxLength(100)]],
    catalogUrl: ['', [Validators.required, Validators.maxLength(500)]],
  });
  readonly synced = output<void>();

  constructor() {
    timer(0, 3000)
      .pipe(
        exhaustMap(() =>
          this.api.birMarketSyncStatus().pipe(
            catchError(() => {
              this.pollingFailed.set(true);
              return EMPTY;
            }),
          ),
        ),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((status) => {
        this.pollingFailed.set(false);
        this.acceptStatus(status);
      });
  }

  protected start(retryOnly = false) {
    if (this.running() || this.saving() || this.enabledCount() === 0) return;
    this.failed.set(false);
    this.starting.set(true);
    (retryOnly ? this.api.retryBirMarketFailures() : this.api.startBirMarketSync())
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.starting.set(false)),
      )
      .subscribe({
        next: (status) => this.acceptStatus(status),
        error: () => this.failed.set(true),
      });
  }

  protected setPriority(store: BirMarketStore, priority: number) {
    if (
      this.running() ||
      this.saving() ||
      !Number.isInteger(priority) ||
      priority < 1 ||
      priority > 10000 ||
      store.priority === priority
    )
      return;
    this.failed.set(false);
    this.saving.set(true);
    this.api
      .setBirMarketStorePriority(store.id, priority)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.saving.set(false)),
      )
      .subscribe({
        next: () => this.stores.reload(),
        error: () => {
          this.failed.set(true);
          this.stores.reload();
        },
      });
  }

  protected showMore() {
    this.visibleCount.update((count) => count + 30);
  }

  protected toggleExpanded() {
    this.expanded.update((value) => !value);
  }

  protected add() {
    if (this.running() || this.saving() || this.form.invalid) return;
    const { name, catalogUrl } = this.form.getRawValue();
    this.failed.set(false);
    this.saving.set(true);
    this.api
      .addBirMarketStore(name.trim(), catalogUrl.trim())
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.saving.set(false)),
      )
      .subscribe({
        next: () => {
          this.form.reset();
          this.stores.reload();
        },
        error: () => this.failed.set(true),
      });
  }

  protected toggle(store: BirMarketStore) {
    if (this.running() || this.saving()) return;
    this.failed.set(false);
    this.saving.set(true);
    this.api
      .setBirMarketStoreEnabled(store.id, !store.isEnabled)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.saving.set(false)),
      )
      .subscribe({ next: () => this.stores.reload(), error: () => this.failed.set(true) });
  }

  private acceptStatus(status: BirMarketSyncStatus) {
    this.status.set(status);
    if (
      status.id &&
      (status.state === 'completed' || status.state === 'failed') &&
      this.lastFinishedId !== status.id
    ) {
      this.lastFinishedId = status.id;
      this.warnings.reload();
      this.failures.reload();
      this.visibleCount.set(30);
      this.synced.emit();
    }
  }
}
