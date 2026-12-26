import { Component, ChangeDetectionStrategy, DestroyRef, inject, signal, computed } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { TranslocoModule } from '@jsverse/transloco';
import { RouterLink } from '@angular/router';
import { Subscription, retry, tap, throwError, timer } from 'rxjs';
import { ShoppingApiService, type AddedItem, type MergedShoppingItem, type MergedShoppingList } from '../api';
import { ShoppingModeBarComponent } from '../shopping-mode-bar';
import { createAsyncState, ERROR_MAPS, groupByCategory, type CategoryGroup, ROUTES, ToastService } from '@yumney/shared/models';
import {
  AsyncStateComponent,
  CATEGORY_KEYS,
  CategorySectionComponent,
  type CategoryKey,
  EmptyStateComponent,
  normalizeCategory,
  IconComponent,
} from '@yumney/ui';
import {
  applyOptimisticAdd,
  expandKey,
  formatSourceQuantity,
  hasCaughtUp,
  setBought,
  sourceLiteral,
  sourceTranslationKey,
  totalOf,
  withoutItem,
} from './merged-list-helpers';

// The merged list is an asynchronous projection. After an add we ask again after
// 200, 400, ... ms, about 5.6 s in total, until it contains the new amount.
const PROJECTION_RETRIES = 7;
const PROJECTION_RETRY_MS = 200;
const PROJECTION_BEHIND = new Error('The projection does not contain the added item yet');

@Component({
  selector: 'yn-merged-list',
  imports: [
    DatePipe,
    FormsModule,
    RouterLink,
    TranslocoModule,
    IconComponent,
    AsyncStateComponent,
    CategorySectionComponent,
    EmptyStateComponent,
    ShoppingModeBarComponent,
  ],
  templateUrl: './merged-list.component.html',
  styleUrl: './merged-list.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MergedListComponent {
  private api = inject(ShoppingApiService);
  private destroyRef = inject(DestroyRef);
  private toasts = inject(ToastService);
  private mutationState = createAsyncState();

  protected list = signal<MergedShoppingList | null>(null);
  protected loading = signal(false);
  protected error = signal<string | null>(null);
  protected newItemName = signal('');
  protected showPastPurchases = signal(false);
  protected expandedItems = signal<ReadonlySet<string>>(new Set());

  private loadRequest?: Subscription;
  private catchUpRequest?: Subscription;

  protected readonly ROUTES = ROUTES;

  protected categoryGroups = computed<CategoryGroup<MergedShoppingItem, CategoryKey>[]>(() => {
    const list = this.list();
    if (!list) return [];
    return groupByCategory(list.items, (item) => normalizeCategory(item.category), {
      order: CATEGORY_KEYS,
    });
  });

  protected totalItems = computed(() => this.list()?.items.length ?? 0);
  /** The items on screen are about to be replaced, e.g. after switching to past purchases. */
  protected isRefreshing = computed(() => this.loading() && this.totalItems() > 0);
  protected boughtItems = computed(() => this.list()?.items.filter((item) => item.isBought).length ?? 0);

  constructor() {
    this.loadList();
  }

  protected onAddItem(): void {
    const name = this.newItemName().trim();
    if (!name) return;

    this.newItemName.set('');
    this.mutationState.execute(
      this.api.addItem({ name }),
      ERROR_MAPS.shopping.merged.add,
      (added) => {
        // Read-after-write across an async projection: add lands in the
        // ShoppingLedger event store + Wolverine outbox, then the projection
        // updates ShoppingLedgerReadItem on its own listener thread. A naive
        // GET right after POST returns the pre-add state, so the new item
        // briefly disappears from the UI. Patch the local signal optimistically
        // first, then re-fetch with backoff until the projection catches up
        // and we can replace the optimistic state with server truth.
        this.list.set(applyOptimisticAdd(this.list(), added));
        this.refreshUntilContains(added);
      },
      (errorKey) => this.error.set(errorKey),
    );
  }

  protected onToggleBought(item: MergedShoppingItem): void {
    const isBought = !item.isBought;
    this.catchUpRequest?.unsubscribe();
    // Optimistic: the merged list is an async projection, so re-reading right away would show the old state.
    this.list.set(setBought(this.list(), item, isBought));
    this.mutationState.execute(
      this.api.checkOffMergedItem({ name: item.itemName, unit: item.unit, isChecked: isBought }),
      ERROR_MAPS.shopping.merged.check,
      () => undefined,
      (errorKey) => {
        this.list.set(setBought(this.list(), item, !isBought));
        this.error.set(errorKey);
      },
    );
  }

  protected onRemoveItem(item: MergedShoppingItem): void {
    this.catchUpRequest?.unsubscribe();
    // Optimistic for the same reason as above.
    this.list.set(withoutItem(this.list(), item));
    this.mutationState.execute(
      // Without amount and unit the API takes off a default amount, e.g. 1 pc of "500 g flour".
      this.api.removeItem({ name: item.itemName, quantity: item.totalQuantity, unit: item.unit ?? undefined }),
      ERROR_MAPS.shopping.merged.remove,
      () => undefined,
      (errorKey) => {
        this.list.update((list) => list && { ...list, items: [...list.items, item] });
        this.error.set(errorKey);
      },
    );
  }

  protected onExport(): void {
    this.mutationState.execute(
      this.api.exportList(),
      ERROR_MAPS.shopping.merged.export,
      (text) => {
        if (text.trim().length === 0) {
          this.toasts.info('shopping.export.nothing');
          return;
        }

        if (navigator.share) {
          navigator
            .share({ text })
            .then(() => this.toasts.success('shopping.export.shared'))
            .catch((shareError: unknown) => {
              // AbortError = user dismissed share sheet; do not fall back.
              if (shareError instanceof DOMException && shareError.name === 'AbortError') return;
              this.copyToClipboard(text);
            });
        } else {
          this.copyToClipboard(text);
        }
      },
      (errorKey) => this.error.set(errorKey),
    );
  }

  protected onKeydown(event: KeyboardEvent): void {
    if (event.key === 'Enter') {
      this.onAddItem();
    }
  }

  protected onRetry(): void {
    this.loadList();
  }

  protected onTogglePastPurchases(): void {
    this.showPastPurchases.update((current) => !current);
    this.loadList();
  }

  protected onToggleExpanded(item: MergedShoppingItem): void {
    const key = expandKey(item);
    this.expandedItems.update((current) => {
      const next = new Set(current);
      if (next.has(key)) {
        next.delete(key);
      } else {
        next.add(key);
      }

      return next;
    });
  }

  protected isExpanded(item: MergedShoppingItem): boolean {
    return this.expandedItems().has(expandKey(item));
  }

  protected readonly sourceTranslationKey = sourceTranslationKey;
  protected readonly sourceLiteral = sourceLiteral;
  protected readonly formatSourceQuantity = formatSourceQuantity;

  private loadList(): void {
    this.cancelListRequests();
    this.loading.set(true);
    this.error.set(null);
    this.loadRequest = this.api
      .getMergedList(this.showPastPurchases())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (list) => {
          this.list.set(list);
          this.loading.set(false);
        },
        error: () => {
          this.error.set('shopping.errors.loadFailed');
          this.loading.set(false);
        },
      });
  }

  private cancelListRequests(): void {
    this.loadRequest?.unsubscribe();
    this.catchUpRequest?.unsubscribe();
    this.loading.set(false);
  }

  private copyToClipboard(text: string): void {
    navigator.clipboard
      .writeText(text)
      .then(() => this.toasts.success('shopping.export.copied'))
      .catch(() => this.error.set('shopping.errors.exportFailed'));
  }

  private refreshUntilContains(added: AddedItem): void {
    const expectedTotal = totalOf(this.list(), added);
    this.cancelListRequests();
    this.catchUpRequest = this.api
      .getMergedList(this.showPastPurchases())
      .pipe(
        tap((list) => {
          if (!hasCaughtUp(list, added, expectedTotal)) throw PROJECTION_BEHIND;
        }),
        retry({
          count: PROJECTION_RETRIES,
          delay: (error, attempt) => (error === PROJECTION_BEHIND ? timer(PROJECTION_RETRY_MS * attempt) : throwError(() => error)),
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (list) => this.list.set(list),
        error: (error) => {
          // Still behind: keep the optimistic state, the next load brings the truth.
          if (error !== PROJECTION_BEHIND) this.error.set('shopping.errors.loadFailed');
        },
      });
  }
}
