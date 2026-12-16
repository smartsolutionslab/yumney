import { roundScaledAmount } from './quantity-rounding';

export interface ScalableIngredient {
  name: string;
  amount: number | null;
  unit: string | null;
}

export function scaleIngredients(
  ingredients: ScalableIngredient[],
  originalServings: number,
  desiredServings: number,
): ScalableIngredient[] {
  if (originalServings <= 0 || originalServings === desiredServings) {
    return ingredients;
  }
  const ratio = desiredServings / originalServings;
  return ingredients.map((ingredient) => ({
    ...ingredient,
    amount: ingredient.amount !== null ? roundScaledAmount(ingredient.amount * ratio, ingredient.amount, ingredient.unit) : null,
  }));
}
