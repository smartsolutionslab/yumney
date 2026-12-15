using SmartSolutionsLab.Yumney.Shared.Quantities;

namespace SmartSolutionsLab.Yumney.Shopping.Client;

/// <summary>One merged item across all of the user's active lists.</summary>
public sealed record MergedShoppingListItemResponse(
	string ItemName,
	decimal DisplayQuantity,
	string? Unit,
	string Category,
	bool IsBought);
