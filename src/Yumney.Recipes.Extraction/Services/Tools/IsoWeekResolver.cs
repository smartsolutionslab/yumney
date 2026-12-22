using System.Globalization;

namespace SmartSolutionsLab.Yumney.Recipes.Extraction.Services.Tools;

/// <summary>
/// Fills in the ISO year and week the meal-plan tools receive from the LLM,
/// where 0 means "current", from the injected clock.
/// </summary>
internal static class IsoWeekResolver
{
	internal static (int Year, int Week) Resolve(int year, int weekNumber, TimeProvider timeProvider)
	{
		var today = timeProvider.GetUtcNow().UtcDateTime;
		var resolvedYear = year > 0 ? year : ISOWeek.GetYear(today);
		var resolvedWeek = weekNumber > 0 ? weekNumber : ISOWeek.GetWeekOfYear(today);
		return (resolvedYear, resolvedWeek);
	}
}
