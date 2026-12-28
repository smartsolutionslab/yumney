import type { AddedItem, ItemSource, ShoppingListItemResponse } from '../api';

// Complete shopping data for specs. Pass only the fields a test is about, so that a
// new field in the API needs a value here and not in every spec.

export function shoppingListItem(overrides: Partial<ShoppingListItemResponse> = {}): ShoppingListItemResponse {
  return {
    identifier: 'item-1',
    name: 'Test item',
    amount: 1,
    unit: null,
    category: 'pantry',
    isChecked: false,
    ...overrides,
  };
}

export function addedItem(overrides: Partial<AddedItem> = {}): AddedItem {
  return {
    itemName: 'Test item',
    quantity: 1,
    unit: null,
    category: 'pantry',
    source: 'manual',
    ledgerIdentifier: 'ledger-1',
    ...overrides,
  };
}

export function itemSource(overrides: Partial<ItemSource> = {}): ItemSource {
  return {
    quantity: 1,
    source: 'manual',
    occurredAt: '2026-03-10T00:00:00Z',
    ...overrides,
  };
}
