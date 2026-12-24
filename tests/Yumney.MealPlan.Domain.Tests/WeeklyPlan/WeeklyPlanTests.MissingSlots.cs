using FluentAssertions;
using SmartSolutionsLab.Yumney.MealPlan.Domain.WeeklyPlan;
using SmartSolutionsLab.Yumney.MealPlan.Domain.WeeklyPlan.Events;
using SmartSolutionsLab.Yumney.Shared.Abstractions;
using SmartSolutionsLab.Yumney.TestBuilders.MealPlan;
using Xunit;

namespace SmartSolutionsLab.Yumney.MealPlan.Domain.Tests.WeeklyPlan;

#pragma warning disable SA1601
public partial class WeeklyPlanTests
#pragma warning restore SA1601
{
	public static TheoryData<string, Action<Domain.WeeklyPlan.WeeklyPlan>> SlotCommandsOnBreakfast() => new()
	{
		{ "AssignRecipe", plan => plan.AssignRecipe(DayOfWeek.Monday, Recipe(), MealType.Breakfast) },
		{ "SetFreetext", plan => plan.SetFreetext(DayOfWeek.Monday, FreetextLabel.From("Pizza"), MealType.Breakfast) },
		{
			"SetLeftover",
			plan => plan.SetLeftover(DayOfWeek.Monday, DayOfWeek.Sunday, MealType.Dinner, SlotRecipeTitle.From("Chili"), MealType.Breakfast)
		},
		{ "ClearSlot", plan => plan.ClearSlot(DayOfWeek.Monday, MealType.Breakfast) },
		{ "AdjustServings", plan => plan.AdjustServings(DayOfWeek.Monday, SlotServings.From(2), MealType.Breakfast) },
		{ "MarkAsCooked", plan => plan.MarkAsCooked(DayOfWeek.Monday, MealType.Breakfast) },
		{ "MarkAsSkipped", plan => plan.MarkAsSkipped(DayOfWeek.Monday, MealType.Breakfast) },
		{ "ResetToPlanned", plan => plan.ResetToPlanned(DayOfWeek.Monday, MealType.Breakfast) },
		{ "SwapSlots", plan => plan.SwapSlots(DayOfWeek.Monday, DayOfWeek.Tuesday, MealType.Breakfast) },
	};

	[Theory]
	[MemberData(nameof(SlotCommandsOnBreakfast))]
	public void SlotCommand_BreakfastWithoutExtendedMode_ThrowsEntityNotFound(string command, Action<Domain.WeeklyPlan.WeeklyPlan> act)
	{
		var plan = WeeklyPlanBuilder.A().Build();

		var invoke = () => act(plan);

		invoke.Should().Throw<EntityNotFoundException>(command)
			.Which.Identifier.Should().Be("Monday/Breakfast");
		plan.Slots.Should().OnlyContain(slot => slot.MealType == MealType.Dinner && slot.IsEmpty, command);
	}

	[Fact]
	public void Slots_ExtendedMode_AreOrderedByDayThenMealType()
	{
		var plan = WeeklyPlanBuilder.A().Build().EnableExtendedMode();

		plan.Slots.Select(slot => ((int)slot.Day * 10) + (int)slot.MealType).Should().BeInAscendingOrder();
		plan.Slots[0].Day.Should().Be(DayOfWeek.Sunday);
		plan.Slots[0].MealType.Should().Be(MealType.Dinner);
	}

	[Fact]
	public void Slots_AfterAssign_ReflectTheChange()
	{
		var plan = WeeklyPlanBuilder.A().Build();
		_ = plan.Slots;

		plan.AssignRecipe(DayOfWeek.Friday, Recipe("Curry"));

		plan.Slots.Single(slot => slot.Day == DayOfWeek.Friday).Recipe!.Title.Value.Should().Be("Curry");
	}

	[Fact]
	public void GetVisibleSlots_DinnerOnly_AreOrderedByDay()
	{
		var plan = WeeklyPlanBuilder.A().Build().EnableExtendedMode().DisableExtendedMode();

		var visible = plan.GetVisibleSlots();

		visible.Select(slot => slot.Day).Should().BeInAscendingOrder();
		visible.Should().OnlyContain(slot => slot.MealType == MealType.Dinner);
	}

	[Fact]
	public void GetUnconfirmedPastMeals_ReturnsOnlyPlannedRecipesBeforeToday_InDayOrder()
	{
		var plan = WeeklyPlanBuilder.A().Build();
		plan.AssignRecipe(DayOfWeek.Wednesday, Recipe("Soup"));
		plan.AssignRecipe(DayOfWeek.Monday, Recipe("Pasta"));
		plan.AssignRecipe(DayOfWeek.Thursday, Recipe("Today"));
		plan.AssignRecipe(DayOfWeek.Tuesday, Recipe("Cooked"));
		plan.MarkAsCooked(DayOfWeek.Tuesday);

		var past = plan.GetUnconfirmedPastMeals(DayOfWeek.Thursday);

		past.Select(slot => slot.Day).Should().Equal(DayOfWeek.Monday, DayOfWeek.Wednesday);
	}

	[Fact]
	public void MarkAsCooked_WithoutIngredients_RaisesEventWithEmptyList()
	{
		var plan = WeeklyPlanBuilder.A().Build();
		plan.AssignRecipe(DayOfWeek.Monday, Recipe());

		plan.MarkAsCooked(DayOfWeek.Monday);

		var cooked = plan.UncommittedEvents.OfType<MealMarkedAsCooked>().Single();
		cooked.Ingredients.Should().NotBeNull().And.BeEmpty();
	}

	[Fact]
	public void MarkAsCooked_WithIngredients_PassesThemOn()
	{
		var plan = WeeklyPlanBuilder.A().Build();
		plan.AssignRecipe(DayOfWeek.Monday, Recipe());
		var ingredients = new[] { new CookedIngredient("Rice", 200m, "g") };

		plan.MarkAsCooked(DayOfWeek.Monday, ingredients: ingredients);

		plan.UncommittedEvents.OfType<MealMarkedAsCooked>().Single().Ingredients.Should().Equal(ingredients);
	}
}
