using System.Text.Json;
using FluentAssertions;
using SmartSolutionsLab.Yumney.Shared.Abstractions;
using SmartSolutionsLab.Yumney.Shared.Quantities;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger.Events;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.ReadModel;
using Xunit;

namespace SmartSolutionsLab.Yumney.Shopping.Infrastructure.Tests.Persistence.ReadModel;

public class MergedListRowsTests
{
	private static readonly DateTime Monday = new(2026, 12, 21, 10, 0, 0, DateTimeKind.Utc);
	private static readonly DateTime Tuesday = Monday.AddDays(1);

	[Fact]
	public void From_ItemAdded_CreatesAnOpenRow()
	{
		var row = Rows(Added("Milk", 2, "l")).Should().ContainSingle().Subject;

		row.Should().BeEquivalentTo(new
		{
			OwnerId = "user-1",
			ItemName = "Milk",
			TotalQuantity = 2m,
			Unit = "l",
			Category = IngredientCategory.Dairy.Value,
			IsBought = false,
			BoughtAt = (DateTime?)null,
			LastUpdated = Monday,
		});
	}

	[Fact]
	public void From_SameItemAddedTwice_SumsTheAmountsAndKeepsBothSources()
	{
		var row = Rows(Added("Milk", 2, "l"), Added("milk", 1, "l") with { OccurredOn = Tuesday })
			.Should().ContainSingle().Subject;

		row.TotalQuantity.Should().Be(3);
		row.ItemName.Should().Be("Milk");
		row.LastUpdated.Should().Be(Tuesday);
		JsonElement.Parse(row.SourcesJson).EnumerateArray()
			.Select(source => source.GetProperty("Quantity").GetDecimal())
			.Should().Equal(2, 1);
	}

	[Fact]
	public void From_SameItemInAnotherUnit_KeepsTwoRows()
	{
		Rows(Added("Milk", 2, "l"), Added("Milk", 500, "ml")).Should().HaveCount(2);
	}

	[Fact]
	public void From_ItemBought_MarksTheRowBought()
	{
		var row = Rows(Added("Milk", 2, "l"), Bought("Milk", 2, "l") with { OccurredOn = Tuesday })
			.Should().ContainSingle().Subject;

		row.IsBought.Should().BeTrue();
		row.BoughtAt.Should().Be(Tuesday);
	}

	[Fact]
	public void From_PurchaseTakenBack_ReopensTheRow()
	{
		var row = Rows(
			Added("Milk", 2, "l"),
			Bought("Milk", 2, "l"),
			new ShoppingItemUndoBought(ItemName.From("Milk"), Amounts(2, "l"))).Should().ContainSingle().Subject;

		row.IsBought.Should().BeFalse();
		row.BoughtAt.Should().BeNull();
	}

	[Fact]
	public void From_ItemThatWasNeverOnTheList_AddsNoRow()
	{
		Rows(
			Bought("Milk", 2, "l"),
			new ShoppingItemConsumed(ItemName.From("Milk"), Amounts(1, "l"), ItemSource.MealPlan),
			new ShoppingItemUndoBought(ItemName.From("Milk"), Amounts(1, "l")),
			new ShoppingItemRemoved(ItemName.From("Milk"), Amounts(1, "l"), null)).Should().BeEmpty();
	}

	[Theory]
	[InlineData(1, 1)]
	[InlineData(0, 2)]
	[InlineData(0, 5)]
	public void From_ItemRemoved_KeepsTheRowOnlyWhileSomethingIsLeft(int expectedRows, int removed)
	{
		Rows(Added("Milk", 2, "l"), new ShoppingItemRemoved(ItemName.From("Milk"), Amounts(removed, "l"), null))
			.Should().HaveCount(expectedRows);
	}

	[Fact]
	public void From_ItemAddedAgainAfterRemoval_StartsOver()
	{
		var row = Rows(
			Added("Milk", 2, "l"),
			Bought("Milk", 2, "l"),
			new ShoppingItemRemoved(ItemName.From("Milk"), Amounts(2, "l"), null),
			Added("Milk", 1, "l")).Should().ContainSingle().Subject;

		row.Should().BeEquivalentTo(new { TotalQuantity = 1m, IsBought = false });
	}

	[Fact]
	public void From_QuantityAdjusted_ReplacesTheAmount()
	{
		Rows(Added("Milk", 2, "l"), new ShoppingItemQuantityAdjusted(ItemName.From("Milk"), Amounts(5, "l")))
			.Should().ContainSingle().Which.TotalQuantity.Should().Be(5);
	}

	[Fact]
	public void From_ItemAddedAgainAfterItWasBought_OpensAFreshRow()
	{
		var row = Rows(Added("Milk", 2, "l"), Bought("Milk", 2, "l"), Added("Milk", 1, "l") with { OccurredOn = Tuesday })
			.Should().ContainSingle().Subject;

		row.Should().BeEquivalentTo(new { TotalQuantity = 1m, IsBought = false, BoughtAt = (DateTime?)null });
		JsonElement.Parse(row.SourcesJson).GetArrayLength().Should().Be(1);
	}

	[Fact]
	public void From_ItemPartlyBought_StaysOpen()
	{
		Rows(Added("Milk", 2, "l"), Bought("Milk", 1, "l")).Should().ContainSingle().Which.IsBought.Should().BeFalse();
	}

	[Fact]
	public void From_SameFoodInTwoLanguages_SharesARow()
	{
		Rows(Added("Tomaten", 500, "g"), Added("tomatoes", 250, "g")).Should().ContainSingle()
			.Which.Should().BeEquivalentTo(new { ItemName = "Tomaten", TotalQuantity = 750m });
	}

	private static IReadOnlyList<ShoppingLedgerReadItem> Rows(params IDomainEvent[] history) => MergedListRows.From("user-1", history);

	private static ShoppingItemAdded Added(string name, decimal amount, string unit) =>
		new(ItemName.From(name), Amounts(amount, unit), ItemSource.Manual) { OccurredOn = Monday };

	private static ShoppingItemBought Bought(string name, decimal amount, string unit) =>
		new(ItemName.From(name), Amounts(amount, unit)) { OccurredOn = Monday };

	private static Quantity Amounts(decimal amount, string unit) => Quantity.Of(Amount.From(amount), Unit.From(unit));
}
