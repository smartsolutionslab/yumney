using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using SmartSolutionsLab.Yumney.MealPlan.Domain.WeeklyPlan;
using SmartSolutionsLab.Yumney.MealPlan.Domain.WeeklyPlan.Events;
using SmartSolutionsLab.Yumney.MealPlan.Infrastructure.Persistence;
using SmartSolutionsLab.Yumney.MealPlan.Infrastructure.Persistence.EventStore.Events;
using SmartSolutionsLab.Yumney.MealPlan.Infrastructure.Persistence.ReadModel;
using Xunit;

namespace SmartSolutionsLab.Yumney.MealPlan.Infrastructure.Tests.Persistence.ReadModel;

public sealed class MealPlanProjectionHandlerTests : IDisposable
{
	private const DayOfWeek Monday = DayOfWeek.Monday;

	private static readonly OwnerIdentifier Owner = OwnerIdentifier.From("owner-1");
	private static readonly WeekIdentifier Week = WeekIdentifier.From("2026-W52");
	private static readonly SlotRecipeReference Lasagne = SlotRecipeReference.From(Guid.CreateVersion7(), "Lasagne");

	private readonly MealPlanDbContext context =
		new(new DbContextOptionsBuilder<MealPlanDbContext>().UseInMemoryDatabase($"plan-{Guid.NewGuid()}").Options);

	private readonly IMealPlanEventStore plans = Substitute.For<IMealPlanEventStore>();
	private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 26, 10, 0, 0, TimeSpan.Zero));
	private readonly MealPlanProjectionHandler projection;

	public MealPlanProjectionHandlerTests() => projection = new MealPlanProjectionHandler(context, plans, clock);

	public void Dispose() => context.Dispose();

	[Fact]
	public async Task Handle_CookedArrivesAfterItsReset_SlotStaysPlanned()
	{
		Stored(NewPlan().AssignRecipe(Monday, Lasagne).MarkAsCooked(Monday).ResetToPlanned(Monday));

		await projection.HandleAsync(new MealResetToPlannedModuleEvent(Owner.Value, Week.Value, new MealResetToPlanned(Monday, MealType.Dinner)));
		await CookedArrivesAsync();

		(await DinnerAsync(Monday)).State.Should().Be(nameof(MealState.Planned));
	}

	[Fact]
	public async Task Handle_FirstEventOfAWeek_CreatesEverySlot()
	{
		Stored(NewPlan().AssignRecipe(Monday, Lasagne, servings: SlotServings.From(3)));

		await CookedArrivesAsync();

		(await context.Set<MealPlanSlotReadItem>().CountAsync()).Should().Be(7);
		(await DinnerAsync(Monday)).Should().BeEquivalentTo(new
		{
			OwnerId = "owner-1",
			Week = "2026-W52",
			ContentType = nameof(SlotContentType.Recipe),
			RecipeIdentifier = (Guid?)Lasagne.Identifier.Value,
			RecipeTitle = "Lasagne",
			Servings = 3,
			LastUpdated = clock.GetUtcNow().UtcDateTime,
		});
	}

	[Fact]
	public async Task Handle_FreetextAndLeftover_FillTheirOwnColumns()
	{
		Stored(NewPlan()
			.SetFreetext(Monday, FreetextLabel.From("Eating out"))
			.SetLeftover(DayOfWeek.Tuesday, Monday, MealType.Dinner, Lasagne.Title));

		await CookedArrivesAsync();

		(await DinnerAsync(Monday)).Should().BeEquivalentTo(new { FreetextLabel = "Eating out", RecipeTitle = (string?)null });
		(await DinnerAsync(DayOfWeek.Tuesday)).Should().BeEquivalentTo(new
		{
			ContentType = nameof(SlotContentType.Leftover),
			LeftoverLabel = LeftoverLabel.ForRecipe(Lasagne.Title).Value,
			LeftoverSourceDay = nameof(DayOfWeek.Monday),
			LeftoverSourceMealType = nameof(MealType.Dinner),
			FreetextLabel = (string?)null,
		});
	}

	[Fact]
	public async Task Handle_ExtendedMode_AddsBreakfastAndLunch()
	{
		Stored(NewPlan().EnableExtendedMode());

		await CookedArrivesAsync();

		(await context.Set<MealPlanSlotReadItem>().CountAsync()).Should().Be(21);
		(await context.Set<MealPlanWeekReadItem>().SingleAsync()).IsExtendedMode.Should().BeTrue();
	}

	[Fact]
	public async Task Handle_OneSlotChanged_LeavesTheOthersUntouched()
	{
		var plan = NewPlan().AssignRecipe(Monday, Lasagne);
		Stored(plan);
		await CookedArrivesAsync();
		var firstRun = clock.GetUtcNow().UtcDateTime;
		clock.Advance(TimeSpan.FromMinutes(5));

		plan.MarkAsCooked(Monday);
		await CookedArrivesAsync();

		(await DinnerAsync(Monday)).LastUpdated.Should().Be(clock.GetUtcNow().UtcDateTime);
		(await DinnerAsync(DayOfWeek.Tuesday)).LastUpdated.Should().Be(firstRun);
	}

	[Fact]
	public async Task Handle_PlanWasDeleted_RemovesItsRows()
	{
		Stored(NewPlan());
		await CookedArrivesAsync();
		plans.FindAsync(Owner, Week, Arg.Any<CancellationToken>()).Returns((WeeklyPlan?)null);

		await CookedArrivesAsync();

		(await context.Set<MealPlanSlotReadItem>().AnyAsync()).Should().BeFalse();
		(await context.Set<MealPlanWeekReadItem>().AnyAsync()).Should().BeFalse();
	}

	private static WeeklyPlan NewPlan() => WeeklyPlan.Create(Owner, Week);

	private void Stored(WeeklyPlan plan) => plans.FindAsync(Owner, Week, Arg.Any<CancellationToken>()).Returns(plan);

	private Task CookedArrivesAsync() => projection.HandleAsync(new MealMarkedAsCookedModuleEvent(
		Owner.Value,
		Week.Value,
		new MealMarkedAsCooked(Monday, MealType.Dinner, Lasagne, SlotServings.Default(), [])));

	private Task<MealPlanSlotReadItem> DinnerAsync(DayOfWeek day) =>
		context.Set<MealPlanSlotReadItem>().SingleAsync(slot => slot.Day == day.ToString() && slot.MealType == nameof(MealType.Dinner));
}
