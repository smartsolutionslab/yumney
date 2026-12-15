namespace SmartSolutionsLab.Yumney.Recipes.Application.Interfaces;

/// <summary>Consumer-flavored shape of an assign-meal request.</summary>
/// <param name="Year">ISO year.</param>
/// <param name="WeekNumber">ISO week number 1-53.</param>
/// <param name="Day">English weekday name (Monday..Sunday).</param>
/// <param name="MealType">One of "Breakfast", "Lunch", "Dinner", "Snack".</param>
/// <param name="RecipeIdentifier">Recipe identifier resolved from a prior search/get.</param>
/// <param name="RecipeTitle">Recipe title for downstream display.</param>
/// <param name="Servings">Optional override for slot servings; null = use recipe default.</param>
public sealed record AssignMealRequest(
	int Year,
	int WeekNumber,
	string Day,
	string MealType,
	Guid RecipeIdentifier,
	string RecipeTitle,
	int? Servings);
