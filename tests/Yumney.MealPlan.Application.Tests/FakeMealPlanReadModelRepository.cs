using SmartSolutionsLab.Yumney.MealPlan.Application.DTOs;
using SmartSolutionsLab.Yumney.MealPlan.Application.Interfaces;
using SmartSolutionsLab.Yumney.MealPlan.Domain.WeeklyPlan;
using SmartSolutionsLab.Yumney.Shared.Paging;

namespace SmartSolutionsLab.Yumney.MealPlan.Application.Tests;

internal sealed class FakeMealPlanReadModelRepository : IMealPlanReadModelRepository
{
	private readonly Dictionary<(string Owner, string Week), WeeklyPlan> store = [];

	public Task<PagedResult<MealHistoryEntryDto>> SearchCookedHistoryAsync(OwnerIdentifier owner, SearchTerm? term, PagingOptions paging, CancellationToken cancellationToken = default)
	{
		IEnumerable<MealHistoryEntryDto> rows = store
			.Where(kv => kv.Key.Owner == owner.Value)
			.SelectMany(kv => kv.Value.Slots
				.Where(slot => slot.State == MealState.Cooked && slot.Recipe is not null)
				.Select(slot => new MealHistoryEntryDto(
					slot.Recipe!.Identifier.Value,
					slot.Recipe.Title.Value,
					kv.Key.Week,
					slot.Day.ToString(),
					slot.MealType.ToString())));

		if (term is not null)
		{
			rows = rows.Where(entry => entry.RecipeTitle.Contains(term.Value, StringComparison.OrdinalIgnoreCase));
		}

		var ordered = rows
			.OrderByDescending(entry => entry.Week)
			.ThenBy(entry => Enum.Parse<DayOfWeek>(entry.Day))
			.ThenBy(entry => Enum.Parse<MealType>(entry.MealType))
			.ToList();

		IReadOnlyList<MealHistoryEntryDto> page = [.. ordered.Skip(paging.Skip).Take(paging.PageSize.Value)];
		return Task.FromResult(page.AsPagedResult(ItemCount.From(ordered.Count), paging));
	}

	public Task<IReadOnlyList<AnalyticsSlotProjection>> GetSlotsInPeriodAsync(
		OwnerIdentifier owner,
		DateOnly periodStart,
		DateOnly periodEndExclusive,
		CancellationToken cancellationToken = default) =>
		Task.FromResult<IReadOnlyList<AnalyticsSlotProjection>>([]);

	public Task<IReadOnlyDictionary<Guid, DateOnly>> GetFirstCookDatesAsync(
		OwnerIdentifier owner,
		IReadOnlyList<Guid> recipeIdentifiers,
		CancellationToken cancellationToken = default) =>
		Task.FromResult<IReadOnlyDictionary<Guid, DateOnly>>(new Dictionary<Guid, DateOnly>());

	public void Seed(WeeklyPlan plan)
	{
		store[(plan.Owner.Value, plan.Week.Value)] = plan;
	}
}
