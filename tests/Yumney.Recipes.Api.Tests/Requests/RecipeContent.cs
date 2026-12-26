using SmartSolutionsLab.Yumney.Recipes.Api.Requests;

namespace SmartSolutionsLab.Yumney.Recipes.Api.Tests.Requests;

public sealed record RecipeContent(
	string Title,
	string? Description,
	List<SaveRecipeIngredient> Ingredients,
	List<SaveRecipeStep> Steps,
	int? Servings,
	int? PrepTimeMinutes,
	int? CookTimeMinutes,
	string? Difficulty,
	string? ImageUrl) : IRecipeContent;
