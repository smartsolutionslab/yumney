import { Component, ChangeDetectionStrategy, inject, signal, computed } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { TranslocoModule } from '@jsverse/transloco';
import { RouterLink } from '@angular/router';
import type { MergedShoppingItem } from '../api';
import { ShoppingModeBarComponent } from '../shopping-mode-bar';
import { groupByCategory, type CategoryGroup, ROUTES } from '@yumney/shared/models';
import {
  AsyncStateComponent,
  CATEGORY_KEYS,
  CategorySectionComponent,
  type CategoryKey,
  EmptyStateComponent,
  normalizeCategory,
  IconComponent,
} from '@yumney/ui';
import { expandKey, formatSourceQuantity, sourceLiteral, sourceTranslationKey } from './merged-list-helpers';
import { MergedListExportService } from './merged-list-export.service';
import { MergedListService } from './merged-list.service';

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
  providers: [MergedListService, MergedListExportService],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MergedListComponent {
  private mergedList = inject(MergedListService);
  private listExport = inject(MergedListExportService);

  protected list = this.mergedList.list.asReadonly();
  protected loading = this.mergedList.loading.asReadonly();
  protected error = this.mergedList.error.asReadonly();
  protected showPastPurchases = this.mergedList.showPastPurchases.asReadonly();
  protected newItemName = signal('');
  protected expandedItems = signal<ReadonlySet<string>>(new Set());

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
    this.mergedList.load();
  }

  protected onAddItem(): void {
    const name = this.newItemName().trim();
    if (!name) return;

    this.newItemName.set('');
    this.mergedList.add(name);
  }

  protected onToggleBought(item: MergedShoppingItem): void {
    this.mergedList.toggleBought(item);
  }

  protected onRemoveItem(item: MergedShoppingItem): void {
    this.mergedList.remove(item);
  }

  protected onExport(): void {
    this.listExport.export((errorKey) => this.mergedList.error.set(errorKey));
  }

  protected onKeydown(event: KeyboardEvent): void {
    if (event.key === 'Enter') {
      this.onAddItem();
    }
  }

  protected onRetry(): void {
    this.mergedList.load();
  }

  protected onTogglePastPurchases(): void {
    this.mergedList.togglePastPurchases();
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
}
