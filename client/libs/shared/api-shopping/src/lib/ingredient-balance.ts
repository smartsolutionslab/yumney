export type Freshness = 'NotTracked' | 'Fresh' | 'UseSoon' | 'CheckIt';

export type IngredientBalanceSource = 'AtHome' | 'Staple';

/** A food's display name per UI language, present when the backend knows the food. */
export interface FoodNames {
  german: string;
  english: string;
}

export interface IngredientBalanceItem {
  itemName: string;
  quantity: number | null;
  unit: string | null;
  category: string;
  source: IngredientBalanceSource;
  freshness: Freshness;
  daysSinceBought: number | null;
  names?: FoodNames | null;
}

export interface IngredientBalance {
  items: IngredientBalanceItem[];
}

export interface MarkAsFrozenRequest {
  name: string;
  unit?: string | null;
}
