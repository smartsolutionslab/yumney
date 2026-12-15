namespace SmartSolutionsLab.Yumney.Shared.Quantities.Foods;

/// <summary>A food the built-in catalogue knows: its key, names and aisle.</summary>
public sealed record CatalogFood(FoodKey Key, FoodNames Names, IngredientCategory Category);
