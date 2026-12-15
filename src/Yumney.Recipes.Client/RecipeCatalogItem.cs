namespace SmartSolutionsLab.Yumney.Recipes.Client;

public sealed record RecipeCatalogItem(
	Guid Identifier,
	string Title,
	int? PrepTimeMinutes,
	int? CookTimeMinutes,
	string? Difficulty,
	IReadOnlyList<string> Tags,
	bool IsFavorite,
	int? Rating);
