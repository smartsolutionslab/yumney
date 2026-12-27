import { DestroyRef, Injectable, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Subscription, retry, tap, throwError, timer } from 'rxjs';
import { createAsyncState, ERROR_MAPS } from '@yumney/shared/models';
import { ShoppingApiService, type AddedItem, type MergedShoppingItem, type MergedShoppingList } from '../api';
import { applyOptimisticAdd, hasCaughtUp, setBought, totalOf, withoutItem } from './merged-list-helpers';

// The merged list is an asynchronous projection. After an add we ask again after
// 200, 400, ... ms, about 5.6 s in total, until it contains the new amount.
const PROJECTION_RETRIES = 7;
const PROJECTION_RETRY_MS = 200;
const PROJECTION_BEHIND = new Error('The projection does not contain the added item yet');

/** Loads the merged list and changes it. Changes show up right away, before the server has processed them. */
@Injectable()
export class MergedListService {
  private api = inject(ShoppingApiService);
  private destroyRef = inject(DestroyRef);
  private mutationState = createAsyncState();
  private loadRequest?: Subscription;
  private catchUpRequest?: Subscription;

  readonly list = signal<MergedShoppingList | null>(null);
  readonly loading = signal(false);
  readonly error = signal<string | null>(null);
  readonly showPastPurchases = signal(false);

  load(): void {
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

  togglePastPurchases(): void {
    this.showPastPurchases.update((current) => !current);
    this.load();
  }

  add(name: string): void {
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

  toggleBought(item: MergedShoppingItem): void {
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

  remove(item: MergedShoppingItem): void {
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

  private cancelListRequests(): void {
    this.loadRequest?.unsubscribe();
    this.catchUpRequest?.unsubscribe();
    this.loading.set(false);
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
