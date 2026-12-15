namespace SmartSolutionsLab.Yumney.Recipes.Application.Interfaces;

/// <summary>Trimmed weekly-plan shape returned to chat tools.</summary>
public sealed record WeeklyPlanLookupResult(
	string Week,
	bool IsExtendedMode,
	IReadOnlyList<WeeklyPlanLookupSlot> Slots);
