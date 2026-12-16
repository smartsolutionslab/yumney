namespace SmartSolutionsLab.Yumney.MealPlan.Client;

/// <summary>One filled or empty slot in the weekly plan.</summary>
public sealed record WeeklyPlanSlotResponse(
	string Day,
	string MealType,
	string ContentType,
	string State,
	Guid? RecipeIdentifier,
	string? RecipeTitle,
	int Servings,
	bool IsEmpty);
