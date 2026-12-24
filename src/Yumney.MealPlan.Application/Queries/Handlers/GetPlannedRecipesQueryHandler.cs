using SmartSolutionsLab.Yumney.MealPlan.Application.DTOs;
using SmartSolutionsLab.Yumney.MealPlan.Domain.WeeklyPlan;
using SmartSolutionsLab.Yumney.Shared.Common;
using SmartSolutionsLab.Yumney.Shared.CQRS;
using SmartSolutionsLab.Yumney.Shared.Outcomes;

namespace SmartSolutionsLab.Yumney.MealPlan.Application.Queries.Handlers;

public sealed class GetPlannedRecipesQueryHandler(IMealPlanEventStore eventStore, ICurrentUser currentUser)
	: IQueryHandler<GetPlannedRecipesQuery, Result<WeeklyPlannedRecipesDto>>
{
	public async Task<Result<WeeklyPlannedRecipesDto>> HandleAsync(
		GetPlannedRecipesQuery query,
		CancellationToken cancellationToken = default)
	{
		var owner = currentUser.AsOwner();

		// Read from the event store: the read model lags behind, so a meal planned a moment ago could be missing.
		var plan = await eventStore.FindAsync(owner, query.Week, cancellationToken) ?? WeeklyPlan.Create(owner, query.Week);
		return plan.ToPlannedRecipesDto();
	}
}
