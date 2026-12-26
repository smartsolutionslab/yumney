using FluentAssertions;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;
using Xunit;

namespace SmartSolutionsLab.Yumney.Shopping.Domain.Tests.ShoppingLedger;

public class ShoppingItemStateTests
{
	[Fact]
	public void AtHome_BoughtMinusConsumedAndRemoved()
	{
		var state = CreateState() with { Bought = A(10), Consumed = A(3), Removed = A(2) };

		state.AtHome.Should().Be(A(5));
	}

	[Fact]
	public void AtHome_NeverNegative()
	{
		var state = CreateState() with { Bought = A(1), Consumed = A(5), Removed = A(3) };

		state.AtHome.Should().Be(A(0));
	}

	[Fact]
	public void AtHome_ZeroWhenNothingBought()
	{
		var state = CreateState();

		state.AtHome.Should().Be(A(0));
	}

	[Fact]
	public void Remaining_OnListMinusBoughtOfList()
	{
		var state = CreateState() with { OnList = A(5), BoughtOfList = A(2), Bought = A(9) };

		state.Remaining.Should().Be(3);
	}

	[Fact]
	public void Remaining_CanBeNegative_WhenOverbought()
	{
		var state = CreateState() with { OnList = A(2), BoughtOfList = A(5) };

		state.Remaining.Should().Be(-3);
	}

	[Theory]
	[InlineData(3, 3, true)]
	[InlineData(3, 4, true)]
	[InlineData(3, 1, false)]
	[InlineData(3, 0, false)]
	[InlineData(0, 0, false)]
	public void IsBought_OnlyWhenTheWholeListEntryIsBought(int onList, int boughtOfList, bool expected)
	{
		var state = CreateState() with { OnList = A(onList), BoughtOfList = A(boughtOfList) };

		state.IsBought.Should().Be(expected);
	}

	[Fact]
	public void GroupKey_CombinesItemNameAndUnit()
	{
		var state = CreateState(unit: Unit.From("L"));

		state.GroupKey.Should().Be("milk|L");
	}

	[Fact]
	public void GroupKey_CaseInsensitiveItemName()
	{
		var state = new ShoppingItemState { ItemName = ItemName.From("MILK"), Unit = Unit.From("L") };

		state.GroupKey.Should().Be("milk|L");
	}

	[Fact]
	public void GroupKey_NullUnit_UsesEmptyString()
	{
		var state = CreateState(unit: null);

		state.GroupKey.Should().Be("milk|");
	}

	private static Amount A(decimal value) => Amount.From(value);

	private static ShoppingItemState CreateState(Unit? unit = null) =>
		new() { ItemName = ItemName.From("Milk"), Unit = unit };
}
