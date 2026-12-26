namespace SmartSolutionsLab.Yumney.Recipes.Api.Requests;

/// <summary>
/// The recipe fields a user can enter, both when saving a new recipe and when updating an existing one.
/// </summary>
public interface IRecipeContent
{
	string Title { get; }

	string? Description { get; }

	List<SaveRecipeIngredient> Ingredients { get; }

	List<SaveRecipeStep> Steps { get; }

	int? Servings { get; }

	int? PrepTimeMinutes { get; }

	int? CookTimeMinutes { get; }

	string? Difficulty { get; }

	string? ImageUrl { get; }
}
