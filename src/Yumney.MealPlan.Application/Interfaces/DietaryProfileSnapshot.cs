namespace SmartSolutionsLab.Yumney.MealPlan.Application.Interfaces;

public sealed record DietaryProfileSnapshot(string? DietaryType, IReadOnlyList<string> Restrictions)
{
	public static DietaryProfileSnapshot Empty { get; } = new(null, []);
}
