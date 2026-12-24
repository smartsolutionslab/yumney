using FluentAssertions;
using SmartSolutionsLab.Yumney.MealPlan.Domain.WeeklyPlan;
using SmartSolutionsLab.Yumney.MealPlan.Infrastructure.Persistence.ReadModel;
using Xunit;

namespace SmartSolutionsLab.Yumney.MealPlan.Infrastructure.Tests.Persistence.ReadModel;

public class MealPlanSlotReadItemTests
{
	private static readonly Guid RecipeIdentifier = Guid.CreateVersion7();

	[Fact]
	public void ShowRecipe_OnLeftoverSlot_ReplacesTheLeftoverColumns()
	{
		var slot = NewSlot();
		slot.ShowLeftover("Leftovers: Soup", DayOfWeek.Monday, MealType.Dinner);

		slot.ShowRecipe(RecipeIdentifier, "Lasagne");

		slot.ContentType.Should().Be(nameof(SlotContentType.Recipe));
		slot.RecipeIdentifier.Should().Be(RecipeIdentifier);
		slot.RecipeTitle.Should().Be("Lasagne");
		slot.LeftoverLabel.Should().BeNull();
		slot.LeftoverSourceDay.Should().BeNull();
		slot.LeftoverSourceMealType.Should().BeNull();
	}

	[Fact]
	public void ShowFreetext_OnRecipeSlot_ReplacesTheRecipeColumns()
	{
		var slot = NewSlot();
		slot.ShowRecipe(RecipeIdentifier, "Lasagne");

		slot.ShowFreetext("Eating out");

		slot.ContentType.Should().Be(nameof(SlotContentType.Freetext));
		slot.FreetextLabel.Should().Be("Eating out");
		slot.RecipeIdentifier.Should().BeNull();
		slot.RecipeTitle.Should().BeNull();
	}

	[Fact]
	public void ShowLeftover_OnFreetextSlot_StoresTheSourceSlot()
	{
		var slot = NewSlot();
		slot.ShowFreetext("Eating out");

		slot.ShowLeftover("Leftovers: Soup", DayOfWeek.Tuesday, MealType.Lunch);

		slot.ContentType.Should().Be(nameof(SlotContentType.Leftover));
		slot.LeftoverLabel.Should().Be("Leftovers: Soup");
		slot.LeftoverSourceDay.Should().Be("Tuesday");
		slot.LeftoverSourceMealType.Should().Be("Lunch");
		slot.FreetextLabel.Should().BeNull();
	}

	[Fact]
	public void ClearContent_KeepsServingsAndState()
	{
		var slot = NewSlot();
		slot.ShowRecipe(RecipeIdentifier, "Lasagne");
		slot.State = nameof(MealState.Cooked);

		slot.ClearContent();

		slot.ContentType.Should().Be(nameof(SlotContentType.Empty));
		slot.RecipeIdentifier.Should().BeNull();
		slot.RecipeTitle.Should().BeNull();
		slot.Servings.Should().Be(4);
		slot.State.Should().Be(nameof(MealState.Cooked));
	}

	[Fact]
	public void SwapContentWith_ExchangesContentServingsAndState()
	{
		var first = NewSlot();
		first.ShowRecipe(RecipeIdentifier, "Lasagne");
		first.State = nameof(MealState.Cooked);
		var second = NewSlot();
		second.ShowFreetext("Eating out");
		second.Servings = 2;

		first.SwapContentWith(second);

		first.ContentType.Should().Be(nameof(SlotContentType.Freetext));
		first.FreetextLabel.Should().Be("Eating out");
		first.RecipeIdentifier.Should().BeNull();
		first.Servings.Should().Be(2);
		first.State.Should().Be(nameof(MealState.Planned));
		second.ContentType.Should().Be(nameof(SlotContentType.Recipe));
		second.RecipeIdentifier.Should().Be(RecipeIdentifier);
		second.FreetextLabel.Should().BeNull();
		second.Servings.Should().Be(4);
		second.State.Should().Be(nameof(MealState.Cooked));
	}

	private static MealPlanSlotReadItem NewSlot() => new()
	{
		OwnerId = "owner-1",
		Week = "2026-W52",
		Day = nameof(DayOfWeek.Wednesday),
		MealType = nameof(MealType.Dinner),
		ContentType = nameof(SlotContentType.Empty),
		Servings = 4,
		State = nameof(MealState.Planned),
	};
}
