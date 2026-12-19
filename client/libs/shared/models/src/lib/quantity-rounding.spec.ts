import { purchaseStep, roundScaledAmount, roundUpForPurchase } from './quantity-rounding';

// The vectors mirror tests/Yumney.Shared.Tests/Common/QuantityRounderTests.cs so the
// recipe view and the shopping list round the same value the same way.
describe('roundUpForPurchase', () => {
  it.each([
    [0.25, 'piece', 1],
    [1.1, 'can', 2],
    [2.5, null, 3],
    [0.3, 'clove', 1],
    [1.5, 'unknown-unit', 2],
  ])('should round %s %s up to whole number %s when the unit is counted', (input, unit, expected) => {
    expect(roundUpForPurchase(input, unit)).toBe(expected);
  });

  it.each([
    [0.25, 'kg', 0.25],
    [0.3, 'l', 0.3],
    [0.31, 'kg', 0.35],
    [1.23, 'kg', 1.3],
    [5.3, 'L', 5.3],
    [2.01, 'l', 2.1],
    [1.1, 'kg', 1.1],
  ])('should round %s %s up to %s when the unit is kg or l', (input, unit, expected) => {
    expect(roundUpForPurchase(input, unit)).toBe(expected);
  });

  it.each([
    [0.4, 'g', 1],
    [42.3, 'g', 43],
    [187.5, 'ml', 190],
    [1001, 'g', 1010],
    [2.5, 'cl', 3],
    [1.2, 'dl', 1.5],
  ])('should round %s %s up to %s when the unit is g, ml, cl or dl', (input, unit, expected) => {
    expect(roundUpForPurchase(input, unit)).toBe(expected);
  });

  it.each([
    [0.25, 'tsp', 0.25],
    [0.5, 'tbsp', 0.5],
    [0.3, 'tsp', 0.5],
    [1.1, 'pinch', 1.25],
    [0.6, 'cup', 0.75],
  ])('should keep quarter steps (%s %s -> %s) when the unit is a spoon', (input, unit, expected) => {
    expect(roundUpForPurchase(input, unit)).toBe(expected);
  });

  it.each([
    [0.3, 'lb', 0.5],
    [1.2, 'oz', 1.5],
    [3.7, 'fl oz', 4],
  ])('should round %s %s up to %s when the unit is imperial', (input, unit, expected) => {
    expect(roundUpForPurchase(input, unit)).toBe(expected);
  });

  it('should return zero and negative values unchanged when there is nothing to buy', () => {
    expect(roundUpForPurchase(0, 'piece')).toBe(0);
    expect(roundUpForPurchase(-1, 'l')).toBe(-1);
  });

  it('should use a coarser step when the amount grows', () => {
    expect(purchaseStep(50, 'g')).toBe(1);
    expect(purchaseStep(500, 'g')).toBe(5);
    expect(purchaseStep(5000, 'g')).toBe(10);
  });
});

describe('roundScaledAmount', () => {
  it.each([
    [0.25, 1, 'tsp', 0.25],
    [0.25, 1, 'piece', 0.25],
    [0.5, 1, null, 0.5],
    [0.001, 1, 'g', 0.01],
  ])('should keep %s (original %s %s) as %s when the scaled amount is small', (scaled, original, unit, expected) => {
    expect(roundScaledAmount(scaled, original, unit)).toBe(expected);
  });

  it.each([
    [2.5, 5, null, 3],
    [1.5, 3, 'piece', 2],
    [66.5, 133, 'g', 67],
    [1.125, 1.5, 'tbsp', 1.13],
    [1.875, 1.25, 'cup', 1.88],
    [1.005, 1.5, 'tbsp', 1.01],
  ])('should round the midpoint %s half away from zero to %s when scaling', (scaled, original, unit, expected) => {
    expect(roundScaledAmount(scaled, original, unit)).toBe(expected);
  });

  it.each([
    [1.5, 1, 'tbsp', 1.5],
    [1.5, 1, 'kg', 1.5],
    [0.67, 2, 'l', 0.67],
    [41.666, 125, 'g', 42],
    [2.25, 3, null, 2],
  ])('should round %s (original %s %s) to %s when the original is a whole number', (scaled, original, unit, expected) => {
    expect(roundScaledAmount(scaled, original, unit)).toBe(expected);
  });

  it('should return zero when the scaled amount is zero', () => {
    expect(roundScaledAmount(0, 1, 'g')).toBe(0);
  });
});
