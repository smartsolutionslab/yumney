namespace SmartSolutionsLab.Yumney.MealPlan.Client;

/// <summary>Body for the assign-recipe POST.</summary>
public sealed record AssignRecipeBody(
	string Day,
	Guid RecipeIdentifier,
	string RecipeTitle,
	string MealType,
	int? Servings);
