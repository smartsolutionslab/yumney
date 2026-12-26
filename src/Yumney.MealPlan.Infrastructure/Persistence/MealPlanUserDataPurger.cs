using Microsoft.EntityFrameworkCore;
using SmartSolutionsLab.Yumney.MealPlan.Application.Interfaces;
using SmartSolutionsLab.Yumney.MealPlan.Domain.WeeklyPlan;
using SmartSolutionsLab.Yumney.MealPlan.Infrastructure.Persistence.ReadModel;
using SmartSolutionsLab.Yumney.Shared.Persistence;
using SmartSolutionsLab.Yumney.Shared.Persistence.EventStore;

namespace SmartSolutionsLab.Yumney.MealPlan.Infrastructure.Persistence;

/// <summary>
/// EF-backed implementation of <see cref="IMealPlanUserDataPurger"/>. Drains the
/// owner's event stream + metadata via the shared
/// <see cref="EventSourcedAggregateDraining"/> helper, then deletes the
/// owner-scoped read-model rows. Holds the projection lock, so a projection
/// that is still working on older events cannot write the rows back.
/// </summary>
/// <param name="context">The module's write-side database, which also maps the read-model tables.</param>
public sealed class MealPlanUserDataPurger(MealPlanDbContext context) : IMealPlanUserDataPurger
{
	public Task PurgeAsync(OwnerIdentifier owner, CancellationToken cancellationToken = default) =>
		context.RebuildProjectionAsync(
			ProjectionScopes.MealPlan(owner.Value),
			ct => DeleteAsync(owner.Value, ct),
			cancellationToken);

	private async Task DeleteAsync(string ownerId, CancellationToken cancellationToken)
	{
		await context.MealPlanAggregates.DrainOwnerAggregatesAsync(context.MealPlanEvents, ownerId, cancellationToken);

		await context.Set<MealPlanSlotReadItem>()
			.Where(slot => slot.OwnerId == ownerId)
			.ExecuteDeleteAsync(cancellationToken);

		await context.Set<MealPlanWeekReadItem>()
			.Where(week => week.OwnerId == ownerId)
			.ExecuteDeleteAsync(cancellationToken);
	}
}
