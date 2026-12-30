import { CurrencyPipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  effect,
  inject,
  signal,
} from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';
import { Observable, finalize, forkJoin } from 'rxjs';
import { imagePath } from '../../core/storefront-api';
import {
  AdminApi,
  AdminProductFilters,
  AdminProductRow,
  ProductFlag,
  productFlags,
  productAttentionFields,
  productStatuses,
} from './admin-api';
import { AdminLanguage } from './admin-language';
import { AdminBirMarket } from './admin-birmarket';
import { adminProblem } from './admin-problem';

@Component({
  imports: [CurrencyPipe, ReactiveFormsModule, RouterLink, TranslocoPipe, AdminBirMarket],
  templateUrl: './admin-products.html',
  styleUrl: './admin-products.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminProducts {
  private readonly api = inject(AdminApi);
  private readonly translations = inject(TranslocoService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly filters = signal<AdminProductFilters>({
    q: '',
    status: 'all',
    categoryId: '',
    audience: '',
    page: 1,
  });

  protected readonly language = inject(AdminLanguage);
  protected readonly statuses = productStatuses;
  protected readonly flags = productFlags;
  protected readonly attentionFields = productAttentionFields;
  protected readonly imagePath = imagePath;
  protected readonly saving = signal(false);
  protected readonly mutationFailed = signal(false);
  protected readonly selected = signal<ReadonlySet<string>>(new Set());
  protected readonly selectedCount = computed(() => this.selected().size);
  protected readonly bulkErrors = signal<string[]>([]);
  protected readonly bulkUpdated = signal<number | null>(null);
  protected readonly bulkForm = inject(NonNullableFormBuilder).group({
    active: 'keep',
    categoryId: '',
    audienceId: '',
    replaceCategories: false,
    replaceAudiences: false,
  });
  protected readonly form = inject(NonNullableFormBuilder).group({
    q: '',
    status: this.filters().status,
    categoryId: '',
    audience: '',
  });
  protected readonly options = rxResource({
    stream: () => forkJoin({ categories: this.api.categories(), audiences: this.api.audiences() }),
  });
  protected readonly products = rxResource({
    params: () => this.filters(),
    stream: ({ params }) => this.api.products(params),
  });
  protected readonly allSelected = computed(() => {
    const items = this.products.hasValue() ? this.products.value().items : [];
    return items.length > 0 && items.every((item) => this.selected().has(item.id));
  });
  protected readonly pageCount = computed(() => {
    if (!this.products.hasValue()) return 1;
    const page = this.products.value();
    return Math.max(1, Math.ceil(page.totalCount / page.pageSize));
  });

  constructor() {
    effect(() => {
      if (!this.products.hasValue()) return;
      const result = this.products.value();
      if (result.page > this.pageCount()) this.page(this.pageCount());
    });
  }

  protected search() {
    this.clearSelection();
    const input = this.form.getRawValue();
    this.filters.set({ ...input, q: input.q.trim(), page: 1 });
    this.mutationFailed.set(false);
  }

  protected refreshAfterSync() {
    this.clearSelection();
    this.products.reload();
    this.options.reload();
  }

  protected page(number: number) {
    this.clearSelection();
    this.filters.update((filters) => ({ ...filters, page: number }));
    this.mutationFailed.set(false);
  }

  protected toggleSelection(id: string, checked: boolean) {
    this.bulkUpdated.set(null);
    this.selected.update((current) => {
      const next = new Set(current);
      if (checked) next.add(id);
      else next.delete(id);
      return next;
    });
    if (!this.selectedCount()) this.clearSelection();
  }

  protected togglePage(checked: boolean) {
    this.bulkUpdated.set(null);
    if (!checked) this.clearSelection();
    else if (this.products.hasValue())
      this.selected.set(new Set(this.products.value().items.map((item) => item.id)));
  }

  protected clearSelection() {
    this.selected.set(new Set());
    this.bulkForm.reset();
    this.bulkErrors.set([]);
    this.bulkUpdated.set(null);
  }

  protected applyBulk() {
    if (this.saving() || this.products.isLoading() || !this.products.hasValue()) return;
    const productIds = this.products
      .value()
      .items.filter((item) => this.selected().has(item.id))
      .map((item) => item.id);
    const input = this.bulkForm.getRawValue();
    const isActive = input.active === 'keep' ? null : input.active === 'activate';
    if (!productIds.length || (isActive === null && !input.categoryId && !input.audienceId)) return;
    const replaceCategories = !!input.categoryId && input.replaceCategories;
    const replaceAudiences = !!input.audienceId && input.replaceAudiences;
    if (
      (replaceCategories || replaceAudiences) &&
      !window.confirm(
        this.translations.translate('admin.bulk.confirmReplace', { count: productIds.length }),
      )
    )
      return;
    this.bulkErrors.set([]);
    this.bulkUpdated.set(null);
    this.mutationFailed.set(false);
    this.saving.set(true);
    this.api
      .bulkEditProducts({
        productIds,
        isActive,
        categoryId: input.categoryId || null,
        audienceId: input.audienceId || null,
        replaceCategories,
        replaceAudiences,
      })
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.saving.set(false)),
      )
      .subscribe({
        next: ({ updated }) => {
          this.clearSelection();
          this.bulkUpdated.set(updated);
          this.products.reload();
        },
        error: (error: unknown) => {
          const messages = adminProblem(error);
          this.bulkErrors.set(
            messages.length ? messages : [this.translations.translate('admin.bulk.failed')],
          );
        },
      });
  }

  protected toggle(item: AdminProductRow, flag: ProductFlag) {
    this.save(this.api.setProductFlag(item.id, flag, !item[flag]));
  }

  protected remove(item: AdminProductRow) {
    if (this.saving()) return;
    const label = this.language.name(item) || item.brand;
    if (!window.confirm(this.translations.translate('admin.deleteConfirm', { name: label })))
      return;

    this.save(this.api.deleteProduct(item.id));
  }

  private save(request: Observable<void>) {
    if (this.saving()) return;
    this.mutationFailed.set(false);
    this.saving.set(true);
    request
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.saving.set(false)),
      )
      .subscribe({
        next: () => {
          this.clearSelection();
          this.products.reload();
        },
        error: () => this.mutationFailed.set(true),
      });
  }
}
