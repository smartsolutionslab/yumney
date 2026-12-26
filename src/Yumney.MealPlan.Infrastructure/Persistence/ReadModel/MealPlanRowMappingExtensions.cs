using SmartSolutionsLab.Yumney.MealPlan.Domain.WeeklyPlan;

namespace SmartSolutionsLab.Yumney.MealPlan.Infrastructure.Persistence.ReadModel;

/// <summary>Copies a plan's current state into read-model rows; the projection sets the timestamps.</summary>
internal static class MealPlanRowMappingExtensions
{
	public static MealPlanWeekReadItem ToWeekRow(this WeeklyPlan plan) => new()
	{
		OwnerId = plan.Owner.Value,
		Week = plan.Week.Value,
		IsExtendedMode = plan.IsExtendedMode,
	};

	public static IReadOnlyList<MealPlanSlotReadItem> ToSlotRows(this WeeklyPlan plan) =>
		[.. plan.Slots.Select(slot => slot.ToRow(plan))];

	private static MealPlanSlotReadItem ToRow(this MealSlot slot, WeeklyPlan plan) => new()
	{
		Id = Guid.CreateVersion7(),
		OwnerId = plan.Owner.Value,
		Week = plan.Week.Value,
		Day = slot.Day.ToString(),
		MealType = slot.MealType.ToString(),
		ContentType = slot.ContentType.ToString(),
		RecipeIdentifier = slot.Recipe?.Identifier.Value,
		RecipeTitle = slot.Recipe?.Title.Value,
		Servings = slot.Servings.Value,
		FreetextLabel = slot.FreetextLabel?.Value,
		LeftoverLabel = slot.LeftoverLabel?.Value,
		LeftoverSourceDay = slot.LeftoverSourceDay?.ToString(),
		LeftoverSourceMealType = slot.LeftoverSourceMealType?.ToString(),
		State = slot.State.ToString(),
	};
}
