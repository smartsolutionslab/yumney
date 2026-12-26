using Aspire.Hosting.Testing;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SmartSolutionsLab.Yumney.Integration.Tests.Fixtures;
using SmartSolutionsLab.Yumney.MealPlan.Domain.WeeklyPlan;
using SmartSolutionsLab.Yumney.MealPlan.Domain.WeeklyPlan.Events;
using SmartSolutionsLab.Yumney.MealPlan.Infrastructure.Persistence;
using SmartSolutionsLab.Yumney.MealPlan.Infrastructure.Persistence.EventStore;
using SmartSolutionsLab.Yumney.MealPlan.Infrastructure.Persistence.EventStore.Events;
using SmartSolutionsLab.Yumney.MealPlan.Infrastructure.Persistence.ReadModel;
using SmartSolutionsLab.Yumney.Shared.Events;
using Wolverine.EntityFrameworkCore;
using Xunit;

namespace SmartSolutionsLab.Yumney.Integration.Tests.MealPlan;

/// <summary>What the in-memory unit tests cannot show: the lock and the transaction of a real PostgreSQL.</summary>
/// <param name="fixture">Shared Aspire host with the meal plan database.</param>
[Collection(AspireCollection.Name)]
public class MealPlanProjectionTests(AspireFixture fixture) : IAsyncLifetime
{
	private const DayOfWeek Monday = DayOfWeek.Monday;

	private static readonly WeekIdentifier Week = WeekIdentifier.From("2026-W52");
	private static readonly SlotRecipeReference Lasagne = SlotRecipeReference.From(Guid.CreateVersion7(), "Lasagne");

	private readonly OwnerIdentifier owner = OwnerIdentifier.From($"planproj-{Guid.NewGuid():N}");

	public Task InitializeAsync() => Task.CompletedTask;

	public async Task DisposeAsync()
	{
		await using var context = await CreateContextAsync();
		var planIds = context.MealPlanAggregates.Where(plan => plan.OwnerId == owner.Value).Select(plan => plan.AggregateId);
		await context.MealPlanEvents.Where(stored => planIds.Contains(stored.AggregateId)).ExecuteDeleteAsync();
		await context.MealPlanAggregates.Where(plan => plan.OwnerId == owner.Value).ExecuteDeleteAsync();
		await context.Set<MealPlanSlotReadItem>().Where(slot => slot.OwnerId == owner.Value).ExecuteDeleteAsync();
		await context.Set<MealPlanWeekReadItem>().Where(week => week.OwnerId == owner.Value).ExecuteDeleteAsync();
	}

	[Fact]
	public async Task Delivery_AllEventsAtOnceInWrongOrder_EndsInThePlansState()
	{
		await using (var context = await CreateContextAsync())
		{
			await StoreOf(context).SaveAsync(
				WeeklyPlan.Create(owner, Week).AssignRecipe(Monday, Lasagne).MarkAsCooked(Monday).ResetToPlanned(Monday));
		}

		MealResetToPlannedModuleEvent reset = new(owner.Value, Week.Value, new MealResetToPlanned(Monday, MealType.Dinner));
		MealMarkedAsCookedModuleEvent cooked = new(
			owner.Value,
			Week.Value,
			new MealMarkedAsCooked(Monday, MealType.Dinner, Lasagne, SlotServings.Default(), []));

		await Task.WhenAll(
			DeliverAsync(projection => projection.HandleAsync(reset)),
			DeliverAsync(projection => projection.HandleAsync(cooked)),
			DeliverAsync(projection => projection.HandleAsync(reset)),
			DeliverAsync(projection => projection.HandleAsync(cooked)));

		await using var verify = await CreateContextAsync();
		var slots = await verify.Set<MealPlanSlotReadItem>().Where(slot => slot.OwnerId == owner.Value).ToListAsync();
		slots.Should().HaveCount(7);
		slots.Should().ContainSingle(slot => slot.RecipeTitle == "Lasagne").Which.State.Should().Be(nameof(MealState.Planned));
	}

	private static MealPlanEventStore StoreOf(MealPlanDbContext context) => new(
		context,
		Substitute.For<IEventBus>(),
		Substitute.For<IDbContextOutbox<MealPlanDbContext>>(),
		NullLogger<MealPlanEventStore>.Instance);

	private async Task DeliverAsync(Func<MealPlanProjectionHandler, Task> deliver)
	{
		await using var context = await CreateContextAsync();
		await deliver(new MealPlanProjectionHandler(context, StoreOf(context), TimeProvider.System));
	}

	private async Task<MealPlanDbContext> CreateContextAsync()
	{
		var connectionString = await fixture.App.GetConnectionStringAsync("mealplandb");
		return new MealPlanDbContext(new DbContextOptionsBuilder<MealPlanDbContext>()
			.UseNpgsql(connectionString, npgsql => npgsql.EnableRetryOnFailure())
			.Options);
	}
}
