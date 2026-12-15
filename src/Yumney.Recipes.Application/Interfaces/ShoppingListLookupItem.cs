namespace SmartSolutionsLab.Yumney.Recipes.Application.Interfaces;

/// <summary>One merged item across all active shopping lists.</summary>
/// <param name="Name">Ingredient name.</param>
/// <param name="Quantity">Display quantity.</param>
/// <param name="Unit">Unit, if any.</param>
/// <param name="Category">Aisle / category label.</param>
/// <param name="IsBought">Whether the item is already checked off.</param>
public sealed record ShoppingListLookupItem(
	string Name,
	decimal Quantity,
	string? Unit,
	string Category,
	bool IsBought);
