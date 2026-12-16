namespace SmartSolutionsLab.Yumney.MealPlan.Application.Interfaces;

public sealed record AnalyticsSlotProjection(
	Guid? RecipeIdentifier,
	string? RecipeTitle,
	string State,
	DateOnly Date);
