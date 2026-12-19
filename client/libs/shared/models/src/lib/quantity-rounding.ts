// Unit-aware rounding for ingredient quantities. Mirrors
// src/Yumney.Shared.Quantities/QuantityRounder.cs so the recipe view, the
// multi-recipe preview and the shopping list round the same value the same
// way. Keep the two in lockstep.
//
// - roundScaledAmount: a recipe scaled to other servings. Rounds to the
//   nearest value, half away from zero (C# MidpointRounding.AwayFromZero).
// - roundUpForPurchase: the shopping display. Rounds up to the purchase step.
//
// Purchase steps: count and unknown units → 1; tbsp, tsp, pinch, dash, cup →
// 0.25; g, mg, ml → 1 below 100, 5 below 1000, else 10; cl → 1; dl → 0.5;
// kg, l → 0.05 below 1, else 0.1; oz, fl oz → 0.5; lb → 0.25.
//
// A non-zero amount never rounds to zero.

const MINIMUM_AMOUNT = 0.01;

const WHOLE_NUMBER_UNITS = new Set([
  '',
  'piece',
  'clove',
  'bunch',
  'can',
  'pack',
  'slice',
  'sprig',
  'sheet',
  'stalk',
  'drop',
  'handful',
  'g',
  'mg',
  'ml',
]);

const FIXED_PURCHASE_STEPS = new Map<string, number>([
  ['tbsp', 0.25],
  ['tsp', 0.25],
  ['pinch', 0.25],
  ['dash', 0.25],
  ['cup', 0.25],
  ['cl', 1],
  ['dl', 0.5],
  ['oz', 0.5],
  ['fl oz', 0.5],
  ['lb', 0.25],
]);

function normalize(unit: string | null | undefined): string {
  return (unit ?? '').trim().toLowerCase();
}

// Binary floats make 1.1 / 0.1 = 11.000000000000002 and 1.005 * 100 =
// 100.49999999999999; cutting to 12 significant digits restores the decimal
// value the backend sees before rounding.
function clean(value: number): number {
  return Number(value.toPrecision(12));
}

export function roundHalfAwayFromZero(value: number, decimals = 0): number {
  const factor = 10 ** decimals;
  const sign = value < 0 ? -1 : 1;
  return clean((sign * Math.round(clean(Math.abs(value) * factor))) / factor);
}

export function purchaseStep(quantity: number, unit: string | null | undefined): number {
  const normalized = normalize(unit);
  const fixed = FIXED_PURCHASE_STEPS.get(normalized);
  if (fixed !== undefined) return fixed;
  if (normalized === 'g' || normalized === 'mg' || normalized === 'ml') {
    if (quantity < 100) return 1;
    return quantity < 1000 ? 5 : 10;
  }
  if (normalized === 'kg' || normalized === 'l') return quantity < 1 ? 0.05 : 0.1;
  return 1;
}

export function roundUpForPurchase(quantity: number, unit: string | null | undefined): number {
  if (quantity <= 0) return quantity;
  const step = purchaseStep(quantity, unit);
  return clean(Math.ceil(clean(quantity / step)) * step);
}

export function roundScaledAmount(scaled: number, original: number, unit: string | null | undefined): number {
  if (scaled <= 0) return scaled;
  const keepsWholeNumbers = Number.isInteger(original) && scaled >= 1 && WHOLE_NUMBER_UNITS.has(normalize(unit));
  const rounded = keepsWholeNumbers ? roundHalfAwayFromZero(scaled) : roundHalfAwayFromZero(scaled, 2);
  return Math.max(rounded, MINIMUM_AMOUNT);
}
