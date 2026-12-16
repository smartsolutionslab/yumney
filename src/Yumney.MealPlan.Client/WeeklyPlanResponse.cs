namespace SmartSolutionsLab.Yumney.MealPlan.Client;

/// <summary>Trimmed weekly-plan shape returned over the wire.</summary>
public sealed record WeeklyPlanResponse(
	string Week,
	bool IsExtendedMode,
	IReadOnlyList<WeeklyPlanSlotResponse> Slots);
