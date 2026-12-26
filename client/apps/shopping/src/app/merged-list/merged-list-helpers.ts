import { roundUpForPurchase } from '@yumney/shared/models';
import type { AddedItem, ItemSource, MergedShoppingItem, MergedShoppingList } from '../api';

export function expandKey(item: Pick<MergedShoppingItem, 'itemName' | 'unit'>): string {
  return `${item.itemName.toLowerCase()}|${item.unit ?? ''}`;
}

// Backend source strings: 'manual', 'chat', or a free-text recipe label.
// Map the well-known cases to a translation key; literal recipe titles fall
// through to a null so the template renders them as-is.
export function sourceTranslationKey(source: ItemSource): string | null {
  const raw = (source.source ?? '').trim().toLowerCase();
  if (raw.length === 0 || raw === 'manual' || raw === 'chat') return 'shopping.sources.manual';
  return null;
}

export function sourceLiteral(source: ItemSource): string {
  return source.source ?? '';
}

export function formatSourceQuantity(source: ItemSource, item: MergedShoppingItem): string {
  if (item.unit) return `${source.quantity} ${item.unit}`;
  return `${source.quantity}`;
}

export function applyOptimisticAdd(list: MergedShoppingList | null, added: AddedItem): MergedShoppingList {
  const current = list ?? { items: [] };
  const matchIndex = current.items.findIndex(
    (item) => item.itemName.toLowerCase() === added.itemName.toLowerCase() && item.unit === added.unit,
  );

  if (matchIndex >= 0) {
    const matched = current.items[matchIndex];
    // Float addition (0.2 + 0.11 = 0.31000000000000005) would leak into the UI; 12 digits are plenty for amounts.
    // A bought item is done: like on the server, adding it again starts over with the new amount.
    const previousQuantity = matched.isBought ? 0 : matched.totalQuantity;
    const totalQuantity = Number((previousQuantity + added.quantity).toPrecision(12));
    const merged: MergedShoppingItem = {
      ...matched,
      isBought: false,
      sources: matched.isBought ? [] : matched.sources,
      totalQuantity,
      displayQuantity: roundUpForPurchase(totalQuantity, matched.unit),
    };
    return { ...current, items: current.items.map((item, index) => (index === matchIndex ? merged : item)) };
  }

  return {
    ...current,
    items: [
      ...current.items,
      {
        itemName: added.itemName,
        totalQuantity: added.quantity,
        displayQuantity: roundUpForPurchase(added.quantity, added.unit),
        unit: added.unit,
        category: added.category,
        isBought: false,
        sources: [],
      },
    ],
  };
}

export function totalOf(list: MergedShoppingList | null, target: Pick<MergedShoppingItem, 'itemName' | 'unit'>): number {
  return list?.items.find((item) => expandKey(item) === expandKey(target))?.totalQuantity ?? 0;
}

/** Whether the list already shows the added item: open again and with at least the expected amount. */
export function hasCaughtUp(
  list: MergedShoppingList,
  added: Pick<MergedShoppingItem, 'itemName' | 'unit'>,
  expectedTotal: number,
): boolean {
  return list.items.some((item) => expandKey(item) === expandKey(added) && !item.isBought && item.totalQuantity >= expectedTotal);
}

export function withoutItem(list: MergedShoppingList | null, target: MergedShoppingItem): MergedShoppingList | null {
  return list && { ...list, items: list.items.filter((item) => expandKey(item) !== expandKey(target)) };
}

export function setBought(list: MergedShoppingList | null, target: MergedShoppingItem, isBought: boolean): MergedShoppingList | null {
  if (!list) return list;
  const key = expandKey(target);
  return {
    ...list,
    items: list.items.map((item) => (expandKey(item) === key ? { ...item, isBought } : item)),
  };
}
