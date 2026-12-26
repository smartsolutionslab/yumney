using Microsoft.EntityFrameworkCore;
using SmartSolutionsLab.Yumney.MealPlan.Domain.WeeklyPlan;
using SmartSolutionsLab.Yumney.MealPlan.Infrastructure.Persistence.EventStore.Events;
using SmartSolutionsLab.Yumney.Shared.Events;
using SmartSolutionsLab.Yumney.Shared.Persistence;

namespace SmartSolutionsLab.Yumney.MealPlan.Infrastructure.Persistence.ReadModel;

/// <summary>
/// Async projection handler that maintains the rows behind meal history and
/// analytics.
///
/// Every event type has its own queue, so events overtake each other. An event
/// therefore only says that the plan of a week changed; its rows are copied from
/// the plan as the event store knows it. Order, redelivery and parallel
/// instances do not matter, and a wrong row heals with the week's next event.
/// </summary>
/// <param name="context">Meal plan database; the same one <paramref name="plans"/> reads from, so both share the transaction.</param>
/// <param name="plans">Loads the plan with every stored event applied.</param>
/// <param name="timeProvider">Clock for the read model's timestamps.</param>
public sealed class MealPlanProjectionHandler(MealPlanDbContext context, IMealPlanEventStore plans, TimeProvider timeProvider)
	: IModuleEventHandler<WeeklyPlanCreatedModuleEvent>,
	  IModuleEventHandler<ExtendedModeEnabledModuleEvent>,
	  IModuleEventHandler<ExtendedModeDisabledModuleEvent>,
	  IModuleEventHandler<RecipeAssignedModuleEvent>,
	  IModuleEventHandler<MealSetAsFreetextModuleEvent>,
	  IModuleEventHandler<LeftoverAssignedModuleEvent>,
	  IModuleEventHandler<MealSlotClearedModuleEvent>,
	  IModuleEventHandler<ServingsAdjustedModuleEvent>,
	  IModuleEventHandler<MealMarkedAsCookedModuleEvent>,
	  IModuleEventHandler<MealMarkedAsSkippedModuleEvent>,
	  IModuleEventHandler<MealResetToPlannedModuleEvent>,
	  IModuleEventHandler<MealSlotsSwappedModuleEvent>
{
#pragma warning disable SA1311
	private static readonly RowIdentity<MealPlanWeekReadItem> weekIdentity =
		new(row => (row.OwnerId, row.Week), (stored, computed) => computed.LastUpdated = stored.LastUpdated);

	private static readonly RowIdentity<MealPlanSlotReadItem> slotIdentity =
		new(row => (row.Day, row.MealType), (stored, computed) => (computed.Id, computed.LastUpdated) = (stored.Id, stored.LastUpdated));
#pragma warning restore SA1311

	public Task HandleAsync(WeeklyPlanCreatedModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		RebuildAsync(moduleEvent, cancellationToken);

	public Task HandleAsync(ExtendedModeEnabledModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		RebuildAsync(moduleEvent, cancellationToken);

	public Task HandleAsync(ExtendedModeDisabledModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		RebuildAsync(moduleEvent, cancellationToken);

	public Task HandleAsync(RecipeAssignedModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		RebuildAsync(moduleEvent, cancellationToken);

	public Task HandleAsync(MealSetAsFreetextModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		RebuildAsync(moduleEvent, cancellationToken);

	public Task HandleAsync(LeftoverAssignedModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		RebuildAsync(moduleEvent, cancellationToken);

	public Task HandleAsync(MealSlotClearedModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		RebuildAsync(moduleEvent, cancellationToken);

	public Task HandleAsync(ServingsAdjustedModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		RebuildAsync(moduleEvent, cancellationToken);

	public Task HandleAsync(MealMarkedAsCookedModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		RebuildAsync(moduleEvent, cancellationToken);

	public Task HandleAsync(MealMarkedAsSkippedModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		RebuildAsync(moduleEvent, cancellationToken);

	public Task HandleAsync(MealResetToPlannedModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		RebuildAsync(moduleEvent, cancellationToken);

	public Task HandleAsync(MealSlotsSwappedModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		RebuildAsync(moduleEvent, cancellationToken);

	private Task RebuildAsync(MealPlanModuleEvent moduleEvent, CancellationToken cancellationToken) =>
		context.RebuildProjectionAsync(
			$"meal-plan:{moduleEvent.OwnerId}:{moduleEvent.Week}",
			ct => SyncWeekAsync(moduleEvent.OwnerId, moduleEvent.Week, ct),
			cancellationToken);

	private async Task SyncWeekAsync(string ownerId, string week, CancellationToken cancellationToken)
	{
		var plan = await plans.FindAsync(OwnerIdentifier.From(ownerId), WeekIdentifier.From(week), cancellationToken);
		var storedWeeks = await context.Set<MealPlanWeekReadItem>()
			.Where(row => row.OwnerId == ownerId && row.Week == week)
			.ToListAsync(cancellationToken);
		var storedSlots = await context.Set<MealPlanSlotReadItem>()
			.Where(row => row.OwnerId == ownerId && row.Week == week)
			.ToListAsync(cancellationToken);

		context.SyncRows(storedWeeks, plan is null ? [] : [plan.ToWeekRow()], weekIdentity);
		context.SyncRows(storedSlots, plan?.ToSlotRows() ?? [], slotIdentity);
		StampChangedRows();
		await context.SaveChangesAsync(cancellationToken);
	}

	private void StampChangedRows()
	{
		var now = timeProvider.GetUtcNow().UtcDateTime;
		var changed = context.ChangeTracker.Entries().Where(entry => entry.State is EntityState.Added or EntityState.Modified);
		foreach (var entry in changed.ToList())
		{
			if (entry.Entity is MealPlanWeekReadItem weekRow) weekRow.LastUpdated = now;
			if (entry.Entity is MealPlanSlotReadItem slotRow) slotRow.LastUpdated = now;
		}
	}
}
