using Microsoft.EntityFrameworkCore;
using SmartSolutionsLab.Yumney.MealPlan.Domain.WeeklyPlan;
using SmartSolutionsLab.Yumney.MealPlan.Infrastructure.Persistence.EventStore.Events;
using SmartSolutionsLab.Yumney.Shared.Events;

namespace SmartSolutionsLab.Yumney.MealPlan.Infrastructure.Persistence.ReadModel;

/// <summary>
/// Async projection handler — rebuilds the meal plan read model from
/// integration events published by the event store.
/// </summary>
/// <param name="context">Meal plan read-model database the projection writes to.</param>
/// <param name="timeProvider">Clock for the read model's timestamps.</param>
public sealed class MealPlanProjectionHandler(MealPlanReadDbContext context, TimeProvider timeProvider)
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
	public async Task HandleAsync(WeeklyPlanCreatedModuleEvent moduleEvent, CancellationToken cancellationToken = default)
	{
		var existing = await GetTrackedWeekAsync(moduleEvent.OwnerId, moduleEvent.Week, cancellationToken);
		if (existing is null)
		{
			context.MealPlanWeekReadItems.Add(new MealPlanWeekReadItem
			{
				OwnerId = moduleEvent.OwnerId,
				Week = moduleEvent.Week,
				IsExtendedMode = false,
				LastUpdated = timeProvider.GetUtcNow().UtcDateTime,
			});
			await context.SaveChangesAsync(cancellationToken);
		}

		await SeedSlotsAsync(moduleEvent, [MealType.Dinner], moduleEvent.Inner.DefaultServings.Value, cancellationToken);
	}

	public async Task HandleAsync(ExtendedModeEnabledModuleEvent moduleEvent, CancellationToken cancellationToken = default)
	{
		await SetExtendedModeAsync(moduleEvent, isExtendedMode: true, cancellationToken);
		MealType[] extendedMeals = [MealType.Breakfast, MealType.Lunch];
		await SeedSlotsAsync(moduleEvent, extendedMeals, moduleEvent.Inner.DefaultServings.Value, cancellationToken);
	}

	public Task HandleAsync(ExtendedModeDisabledModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		SetExtendedModeAsync(moduleEvent, isExtendedMode: false, cancellationToken);

	public Task HandleAsync(RecipeAssignedModuleEvent moduleEvent, CancellationToken cancellationToken = default)
	{
		var inner = moduleEvent.Inner;
		return UpdateSlotAsync(
			SlotCoordinate.For(moduleEvent, inner.Day, inner.MealType),
			slot =>
			{
				slot.ShowRecipe(inner.Recipe.Identifier.Value, inner.Recipe.Title.Value);
				slot.Servings = inner.Servings?.Value ?? slot.Servings;
			},
			cancellationToken);
	}

	public Task HandleAsync(MealSetAsFreetextModuleEvent moduleEvent, CancellationToken cancellationToken = default)
	{
		var inner = moduleEvent.Inner;
		return UpdateSlotAsync(
			SlotCoordinate.For(moduleEvent, inner.Day, inner.MealType),
			slot => slot.ShowFreetext(inner.Label.Value),
			cancellationToken);
	}

	public Task HandleAsync(LeftoverAssignedModuleEvent moduleEvent, CancellationToken cancellationToken = default)
	{
		var inner = moduleEvent.Inner;
		var label = LeftoverLabel.ForRecipe(inner.SourceRecipeTitle).Value;
		return UpdateSlotAsync(
			SlotCoordinate.For(moduleEvent, inner.Day, inner.MealType),
			slot =>
			{
				slot.ShowLeftover(label, inner.SourceDay, inner.SourceMealType);
				slot.Servings = inner.Servings?.Value ?? slot.Servings;
			},
			cancellationToken);
	}

	public Task HandleAsync(MealSlotClearedModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		UpdateSlotAsync(
			SlotCoordinate.For(moduleEvent, moduleEvent.Inner.Day, moduleEvent.Inner.MealType),
			slot => slot.ClearContent(),
			cancellationToken);

	public Task HandleAsync(ServingsAdjustedModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		UpdateSlotAsync(
			SlotCoordinate.For(moduleEvent, moduleEvent.Inner.Day, moduleEvent.Inner.MealType),
			slot => slot.Servings = moduleEvent.Inner.Servings.Value,
			cancellationToken);

	public Task HandleAsync(MealMarkedAsCookedModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		SetStateAsync(SlotCoordinate.For(moduleEvent, moduleEvent.Inner.Day, moduleEvent.Inner.MealType), MealState.Cooked, cancellationToken);

	public Task HandleAsync(MealMarkedAsSkippedModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		SetStateAsync(SlotCoordinate.For(moduleEvent, moduleEvent.Inner.Day, moduleEvent.Inner.MealType), MealState.Skipped, cancellationToken);

	public Task HandleAsync(MealResetToPlannedModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		SetStateAsync(SlotCoordinate.For(moduleEvent, moduleEvent.Inner.Day, moduleEvent.Inner.MealType), MealState.Planned, cancellationToken);

	public async Task HandleAsync(MealSlotsSwappedModuleEvent moduleEvent, CancellationToken cancellationToken = default)
	{
		var inner = moduleEvent.Inner;
		var first = await GetOrCreateTrackedSlotAsync(SlotCoordinate.For(moduleEvent, inner.Day1, inner.MealType), cancellationToken);
		var second = await GetOrCreateTrackedSlotAsync(SlotCoordinate.For(moduleEvent, inner.Day2, inner.MealType), cancellationToken);

		first.SwapContentWith(second);

		var now = timeProvider.GetUtcNow().UtcDateTime;
		first.LastUpdated = now;
		second.LastUpdated = now;
		await context.SaveChangesAsync(cancellationToken);
	}

	private async Task SetExtendedModeAsync(MealPlanModuleEvent moduleEvent, bool isExtendedMode, CancellationToken cancellationToken)
	{
		var weekItem = await GetTrackedWeekAsync(moduleEvent.OwnerId, moduleEvent.Week, cancellationToken);
		if (weekItem is null) return;

		weekItem.IsExtendedMode = isExtendedMode;
		weekItem.LastUpdated = timeProvider.GetUtcNow().UtcDateTime;
		await context.SaveChangesAsync(cancellationToken);
	}

	private async Task SeedSlotsAsync(
		MealPlanModuleEvent moduleEvent,
		MealType[] mealTypes,
		int defaultServings,
		CancellationToken cancellationToken)
	{
		foreach (var day in WeekDays.MondayToSunday)
		{
			foreach (var mealType in mealTypes)
			{
				await UpsertSlotAsync(SlotCoordinate.For(moduleEvent, day, mealType), defaultServings, cancellationToken);
			}
		}
	}

	private Task SetStateAsync(SlotCoordinate coordinate, MealState state, CancellationToken cancellationToken) =>
		UpdateSlotAsync(coordinate, slot => slot.State = state.ToString(), cancellationToken);

	private async Task UpdateSlotAsync(SlotCoordinate coordinate, Action<MealPlanSlotReadItem> apply, CancellationToken cancellationToken)
	{
		var slot = await GetOrCreateTrackedSlotAsync(coordinate, cancellationToken);
		apply(slot);
		slot.LastUpdated = timeProvider.GetUtcNow().UtcDateTime;
		await context.SaveChangesAsync(cancellationToken);
	}

	// PostgreSQL atomic upsert. Idempotent and concurrency-safe — multiple
	// projection handlers seeding overlapping slot rows produce one row each
	// without throwing. Used both by the week-seeding handlers
	// (WeeklyPlanCreated, ExtendedModeEnabled) and by the on-demand
	// materialisation in GetOrCreateTrackedSlotAsync.
	private Task<int> UpsertSlotAsync(SlotCoordinate slot, int defaultServings, CancellationToken cancellationToken)
	{
		var newId = Guid.CreateVersion7();
		var emptyContent = SlotContentType.Empty.ToString();
		var plannedState = MealState.Planned.ToString();
		var now = timeProvider.GetUtcNow().UtcDateTime;
		var ownerValue = slot.OwnerValue;
		var weekValue = slot.WeekValue;
		var dayName = slot.DayName;
		var mealTypeName = slot.MealTypeName;

		return context.Database.ExecuteSqlAsync(
			$@"INSERT INTO ""MealPlanSlotReadItems""
				(""Id"", ""OwnerId"", ""Week"", ""Day"", ""MealType"", ""ContentType"", ""Servings"", ""State"", ""LastUpdated"")
			   VALUES ({newId}, {ownerValue}, {weekValue}, {dayName}, {mealTypeName}, {emptyContent}, {defaultServings}, {plannedState}, {now})
			   ON CONFLICT (""OwnerId"", ""Week"", ""Day"", ""MealType"") DO NOTHING",
			cancellationToken);
	}

	private Task<MealPlanWeekReadItem?> GetTrackedWeekAsync(string ownerId, string week, CancellationToken cancellationToken) =>
		context.MealPlanWeekReadItems
			.AsTracking()
			.FirstOrDefaultAsync(row => row.OwnerId == ownerId && row.Week == week, cancellationToken);

	private Task<MealPlanSlotReadItem?> GetTrackedSlotAsync(SlotCoordinate slot, CancellationToken cancellationToken)
	{
		var ownerValue = slot.OwnerValue;
		var weekValue = slot.WeekValue;
		var dayName = slot.DayName;
		var mealTypeName = slot.MealTypeName;
		return context.MealPlanSlotReadItems
			.AsTracking()
			.FirstOrDefaultAsync(
				row => row.OwnerId == ownerValue && row.Week == weekValue && row.Day == dayName && row.MealType == mealTypeName,
				cancellationToken);
	}

	// Slot-mutation events (RecipeAssigned, MealSetAsFreetext, MarkedAsCooked,
	// etc.) can race ahead of the WeeklyPlanCreated event that seeds the
	// week's slot rows — Wolverine's local in-process bus dispatches the two
	// concurrently, and the slot writer can run before the seeder commits.
	// Falling back to a silent no-op (the previous behaviour) silently dropped
	// the user's update from the read model.
	//
	// We materialise the row through a PostgreSQL upsert: atomic INSERT … ON
	// CONFLICT DO NOTHING gives us a guaranteed-present row without throwing
	// duplicate-key exceptions, which would otherwise abort the WeeklyPlanCreated
	// handler's batched 7-slot insert and dead-letter that message.
	private async Task<MealPlanSlotReadItem> GetOrCreateTrackedSlotAsync(SlotCoordinate slot, CancellationToken cancellationToken)
	{
		var existing = await GetTrackedSlotAsync(slot, cancellationToken);
		if (existing is not null) return existing;

		await UpsertSlotAsync(slot, SlotServings.DefaultValue, cancellationToken);

		var materialised = await GetTrackedSlotAsync(slot, cancellationToken);
		return materialised ?? throw new InvalidOperationException(
			$"Slot upsert succeeded but no row is visible for {slot.OwnerValue}/{slot.WeekValue}/{slot.Day}/{slot.MealType}.");
	}
}
