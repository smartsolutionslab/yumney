import type { RecipeDetail, RecipeListItem } from '../api';

// Complete recipes for specs. Pass only the fields a test is about, so that a
// new field in the API needs a value here and not in every spec.

export function recipeListItem(overrides: Partial<RecipeListItem> = {}): RecipeListItem {
  return {
    identifier: 'r1',
    title: 'Test recipe',
    description: null,
    servings: 4,
    prepTimeMinutes: null,
    cookTimeMinutes: null,
    difficulty: null,
    imageUrl: null,
    createdAt: '2026-03-10T00:00:00Z',
    tags: [],
    isFavorite: false,
    rating: null,
    hasNotes: false,
    ...overrides,
  };
}

export function recipeDetail(overrides: Partial<RecipeDetail> = {}): RecipeDetail {
  return {
    identifier: 'r1',
    title: 'Test recipe',
    description: null,
    servings: 4,
    prepTimeMinutes: null,
    cookTimeMinutes: null,
    difficulty: null,
    imageUrl: null,
    sourceUrl: null,
    createdAt: '2026-03-10T00:00:00Z',
    ingredients: [],
    steps: [],
    tags: [],
    isFavorite: false,
    rating: null,
    notes: null,
    ...overrides,
  };
}
