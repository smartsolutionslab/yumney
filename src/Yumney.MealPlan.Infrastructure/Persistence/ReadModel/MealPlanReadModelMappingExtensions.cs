using SmartSolutionsLab.Yumney.MealPlan.Application.DTOs;
using SmartSolutionsLab.Yumney.MealPlan.Domain.WeeklyPlan;

namespace SmartSolutionsLab.Yumney.MealPlan.Infrastructure.Persistence.ReadModel;

public static class MealPlanReadModelMappingExtensions
{
	public static MealHistoryEntryDto ToHistoryEntryDto(this MealPlanSlotReadItem row) =>
		new(
			row.RecipeIdentifier,
			row.RecipeTitle ?? string.Empty,
			row.Week,
			row.Day,
			row.MealType);

	public static IReadOnlyList<MealHistoryEntryDto> ToHistoryEntryDtos(this IEnumerable<MealPlanSlotReadItem> rows) =>
		rows
			.Select(row => row.ToHistoryEntryDto())
			.ToList();
}
