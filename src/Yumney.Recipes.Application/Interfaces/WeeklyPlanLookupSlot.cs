namespace SmartSolutionsLab.Yumney.Recipes.Application.Interfaces;

/// <summary>One slot in the consumer-flavored weekly plan.</summary>
public sealed record WeeklyPlanLookupSlot(
	string Day,
	string MealType,
	Guid? RecipeIdentifier,
	string? RecipeTitle,
	int Servings,
	bool IsEmpty);
