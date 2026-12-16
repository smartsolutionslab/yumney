import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { TranslocoModule } from '@jsverse/transloco';
import { type Observable, switchMap } from 'rxjs';
import { createAsyncState, ERROR_MAPS, ToastService } from '@yumney/shared/models';
import { IconComponent, MessageBannerComponent } from '@yumney/ui';
import { ShoppingApiService, type ShoppingMode } from '../api';

/**
 * Start / end a shopping trip from the merged list. While a trip runs, items added to the list are
 * counted as "added while shopping" and reported when the trip ends.
 */
@Component({
  selector: 'yn-shopping-mode-bar',
  standalone: true,
  imports: [DatePipe, TranslocoModule, IconComponent, MessageBannerComponent],
  templateUrl: './shopping-mode-bar.component.html',
  styleUrl: './shopping-mode-bar.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ShoppingModeBarComponent {
  private api = inject(ShoppingApiService);
  private toasts = inject(ToastService);
  private state = createAsyncState();

  protected mode = signal<ShoppingMode | null>(null);
  protected busy = this.state.isLoading;
  protected error = signal<string | null>(null);

  constructor() {
    this.refresh();
  }

  protected onStart(): void {
    this.error.set(null);
    this.state.execute(
      this.api.startShoppingMode().pipe(switchMap(() => this.api.getShoppingMode())),
      ERROR_MAPS.shopping.merged.shoppingMode,
      (mode) => this.mode.set(mode),
      (errorKey) => this.error.set(errorKey),
    );
  }

  protected onEnd(): void {
    this.error.set(null);
    // Read the count right before ending: the trip's pending changes reset when it ends.
    this.state.execute(
      this.api
        .getShoppingMode()
        .pipe(switchMap((before) => this.api.endShoppingMode(true).pipe(switchMap(() => this.reportEnded(before))))),
      ERROR_MAPS.shopping.merged.shoppingMode,
      (mode) => this.mode.set(mode),
      (errorKey) => this.error.set(errorKey),
    );
  }

  private refresh(): void {
    this.state.execute(
      this.api.getShoppingMode(),
      ERROR_MAPS.shopping.merged.shoppingMode,
      (mode) => this.mode.set(mode),
      (errorKey) => this.error.set(errorKey),
    );
  }

  private reportEnded(before: ShoppingMode): Observable<ShoppingMode> {
    if (before.pendingChangesCount > 0) {
      this.toasts.info('shopping.mode.endedWithChanges', { count: before.pendingChangesCount });
    } else {
      this.toasts.success('shopping.mode.ended');
    }

    return this.api.getShoppingMode();
  }
}
