import type { MergedShoppingList } from '../api';
import { addedItem, itemSource } from '../testing/shopping-fixtures';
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

const list: MergedShoppingList = {
  items: [
    {
      itemName: 'Eggs',
      totalQuantity: 6,
      displayQuantity: 6,
      unit: null,
      category: 'dairy',
      isBought: false,
      sources: [],
    },
    {
      itemName: 'Flour',
      totalQuantity: 500,
      displayQuantity: 500,
      unit: 'g',
      category: 'pantry',
      isBought: false,
      sources: [],
    },
  ],
};

// The API type rules a missing source out; the helpers still guard against one at runtime.
const missingSource = null as unknown as string;

describe('sourceTranslationKey', () => {
  it('maps "manual" to the manual key', () => {
    expect(sourceTranslationKey(itemSource({ source: 'manual' }))).toBe('shopping.sources.manual');
  });

  it('maps "chat" to the manual key', () => {
    expect(sourceTranslationKey(itemSource({ source: 'chat' }))).toBe('shopping.sources.manual');
  });

  it('maps null/empty/whitespace source to the manual key', () => {
    expect(sourceTranslationKey(itemSource({ source: missingSource }))).toBe('shopping.sources.manual');
    expect(sourceTranslationKey(itemSource({ source: '   ' }))).toBe('shopping.sources.manual');
  });

  it('returns null for free-text recipe labels', () => {
    expect(sourceTranslationKey(itemSource({ source: 'Pasta Carbonara' }))).toBeNull();
  });

  it('is case-insensitive for the well-known cases', () => {
    expect(sourceTranslationKey(itemSource({ source: 'MANUAL' }))).toBe('shopping.sources.manual');
  });
});

describe('sourceLiteral', () => {
  it('returns the raw source string', () => {
    expect(sourceLiteral(itemSource({ source: 'Pasta' }))).toBe('Pasta');
  });

  it('returns empty string when source is null', () => {
    expect(sourceLiteral(itemSource({ source: missingSource }))).toBe('');
  });
});

describe('formatSourceQuantity', () => {
  it('appends the unit when the item has one', () => {
    expect(formatSourceQuantity(itemSource({ source: 'manual', quantity: 200 }), list.items[1])).toBe('200 g');
  });

  it('omits the unit when the item has none', () => {
    expect(formatSourceQuantity(itemSource({ source: 'manual', quantity: 6 }), list.items[0])).toBe('6');
  });
});

describe('expandKey', () => {
  it('lowercases the name and includes the unit', () => {
    expect(expandKey(list.items[1])).toBe('flour|g');
  });

  it('uses empty unit for null', () => {
    expect(expandKey(list.items[0])).toBe('eggs|');
  });
});

describe('applyOptimisticAdd', () => {
  it('merges into an existing item with the same name+unit', () => {
    const added = addedItem({ itemName: 'Eggs', quantity: 4, unit: null, category: 'dairy' });

    const result = applyOptimisticAdd(list, added);

    expect(result.items).toHaveLength(2);
    expect(result.items[0]).toMatchObject({ itemName: 'Eggs', totalQuantity: 10, displayQuantity: 10 });
  });

  it('appends a new item when no match exists', () => {
    const added = addedItem({ itemName: 'Salt', quantity: 1, unit: 'tsp', category: 'pantry' });

    const result = applyOptimisticAdd(list, added);

    expect(result.items).toHaveLength(3);
    expect(result.items[2]).toMatchObject({ itemName: 'Salt', totalQuantity: 1, unit: 'tsp' });
  });

  it('matches case-insensitively on name', () => {
    const added = addedItem({ itemName: 'EGGS', quantity: 2, unit: null, category: 'dairy' });

    const result = applyOptimisticAdd(list, added);

    expect(result.items).toHaveLength(2);
    expect(result.items[0].totalQuantity).toBe(8);
  });

  it('treats different units as distinct items', () => {
    const added = addedItem({ itemName: 'Flour', quantity: 1, unit: 'kg', category: 'pantry' });

    const result = applyOptimisticAdd(list, added);

    expect(result.items).toHaveLength(3);
  });

  it('should round the merged display quantity up like the backend when the total is fractional', () => {
    const withButter: MergedShoppingList = {
      items: [
        { itemName: 'Butter', totalQuantity: 0.2, displayQuantity: 0.25, unit: 'kg', category: 'dairy', isBought: false, sources: [] },
      ],
    };
    const added = addedItem({ itemName: 'Butter', quantity: 0.11, unit: 'kg', category: 'dairy' });

    const result = applyOptimisticAdd(withButter, added);

    expect(result.items[0]).toMatchObject({ totalQuantity: 0.31, displayQuantity: 0.35 });
  });

  it('should round a new item up to its purchase step when it is appended', () => {
    const added = addedItem({ itemName: 'Onion', quantity: 0.5, unit: 'piece', category: 'produce' });

    const result = applyOptimisticAdd(list, added);

    expect(result.items[2]).toMatchObject({ totalQuantity: 0.5, displayQuantity: 1 });
  });

  it('should start over with the new amount when the item was already bought', () => {
    const bought: MergedShoppingList = {
      items: [{ ...list.items[0], isBought: true, sources: [itemSource({ source: 'manual', quantity: 6 })] }],
    };
    const added = addedItem({ itemName: 'Eggs', quantity: 4, unit: null, category: 'dairy' });

    const result = applyOptimisticAdd(bought, added);

    expect(result.items).toEqual([{ ...list.items[0], totalQuantity: 4, displayQuantity: 4 }]);
  });

  it('handles a null initial list', () => {
    const added = addedItem({ itemName: 'Eggs', quantity: 2, unit: null, category: 'dairy' });

    const result = applyOptimisticAdd(null, added);

    expect(result.items).toHaveLength(1);
    expect(result.items[0].itemName).toBe('Eggs');
  });
});

describe('totalOf', () => {
  it('should give the total of the item regardless of case', () => {
    expect(totalOf(list, { itemName: 'EGGS', unit: null })).toBe(6);
  });

  it('should be 0 when the unit differs or there is no list', () => {
    expect(totalOf(list, { itemName: 'Eggs', unit: 'kg' })).toBe(0);
    expect(totalOf(null, { itemName: 'Eggs', unit: null })).toBe(0);
  });
});

describe('hasCaughtUp', () => {
  const eggs = { itemName: 'eggs', unit: null };

  it('should be true when the open item has at least the expected amount', () => {
    expect(hasCaughtUp(list, eggs, 6)).toBe(true);
  });

  it('should be false when the amount is still the old one', () => {
    expect(hasCaughtUp(list, eggs, 7)).toBe(false);
  });

  it('should be false when the item still shows as bought', () => {
    expect(hasCaughtUp({ items: [{ ...list.items[0], isBought: true }] }, eggs, 1)).toBe(false);
  });
});

describe('withoutItem', () => {
  it('should drop only the given item', () => {
    expect(withoutItem(list, list.items[0])?.items).toEqual(list.items.slice(1));
  });
});

describe('setBought', () => {
  it('should flip only the matching item', () => {
    const updated = setBought(list, list.items[0], true);

    expect(updated?.items.map((item) => item.isBought)).toEqual([true, ...list.items.slice(1).map((item) => item.isBought)]);
  });

  it('should leave a missing list alone', () => {
    expect(setBought(null, list.items[0], true)).toBeNull();
  });
});
