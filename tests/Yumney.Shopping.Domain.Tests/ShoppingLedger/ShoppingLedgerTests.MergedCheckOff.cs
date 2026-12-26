using FluentAssertions;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger.Events;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;
using Xunit;

namespace SmartSolutionsLab.Yumney.Shopping.Domain.Tests.ShoppingLedger;

#pragma warning disable SA1601
public partial class ShoppingLedgerTests
#pragma warning restore SA1601
{
	[Fact]
	public void MarkRemainingBought_OpenItem_BuysTheRemainingAmount()
	{
		var ledger = Domain.ShoppingLedger.ShoppingLedger.Create(Owner("user-123"));
		ledger.AddItem(N("Milk"), Q(3, "L"), ItemSource.Manual);
		ledger.MarkBought(N("Milk"), Q(1, "L"));

		ledger.MarkRemainingBought(N("Milk"), Unit.From("L"));

		ledger.UncommittedEvents.OfType<ShoppingItemBought>().Last().Quantity.Should().Be(Q(2, "L"));
	}

	[Fact]
	public void MarkRemainingBought_FullyBoughtItem_RaisesNoFurtherPurchase()
	{
		var ledger = Domain.ShoppingLedger.ShoppingLedger.Create(Owner("user-123"));
		ledger.AddItem(N("Milk"), Q(1, "L"), ItemSource.Manual);
		ledger.MarkBought(N("Milk"), Q(1, "L"));

		ledger.MarkRemainingBought(N("Milk"), Unit.From("L"));

		ledger.UncommittedEvents.OfType<ShoppingItemBought>().Should().ContainSingle();
	}

	[Fact]
	public void MarkRemainingBought_UnknownItem_RaisesNoEvent()
	{
		var ledger = Domain.ShoppingLedger.ShoppingLedger.Create(Owner("user-123"));

		ledger.MarkRemainingBought(N("Milk"), Unit.From("L"));

		ledger.UncommittedEvents.Should().BeEmpty();
	}

	[Fact]
	public void RevertListPurchases_BoughtItem_TakesBackTheWholeEntry()
	{
		var ledger = Domain.ShoppingLedger.ShoppingLedger.Create(Owner("user-123"));
		ledger.AddItem(N("Milk"), Q(3, "L"), ItemSource.Manual);
		ledger.MarkRemainingBought(N("Milk"), Unit.From("L"));

		ledger.RevertListPurchases(N("Milk"), Unit.From("L"));

		ledger.Items.Values.Single().Bought.Should().Be(Amount.From(0));
	}

	[Fact]
	public void RevertListPurchases_NothingBought_RaisesNoEvent()
	{
		var ledger = Domain.ShoppingLedger.ShoppingLedger.Create(Owner("user-123"));
		ledger.AddItem(N("Milk"), Q(1, "L"), ItemSource.Manual);

		ledger.RevertListPurchases(N("Milk"), Unit.From("L"));

		ledger.UncommittedEvents.OfType<ShoppingItemUndoBought>().Should().BeEmpty();
	}

	[Fact]
	public void AddItem_AfterItWasBought_StartsANewEntry()
	{
		var ledger = Domain.ShoppingLedger.ShoppingLedger.Create(Owner("user-123"));
		ledger.AddItem(N("Milk"), Q(2, "L"), ItemSource.Manual);
		ledger.MarkRemainingBought(N("Milk"), Unit.From("L"));

		ledger.AddItem(N("Milk"), Q(1, "L"), ItemSource.Manual);

		var milk = ledger.Items.Values.Single();
		milk.OnList.Should().Be(Amount.From(1));
		milk.Remaining.Should().Be(1);
		milk.IsBought.Should().BeFalse();
		milk.AtHome.Should().Be(Amount.From(2));
	}

	[Fact]
	public void AddItem_WhileStillOpen_AddsToTheEntry()
	{
		var ledger = Domain.ShoppingLedger.ShoppingLedger.Create(Owner("user-123"));
		ledger.AddItem(N("Tomaten"), Q(500, "g"), ItemSource.Manual);

		ledger.AddItem(N("tomatoes"), Q(250, "g"), ItemSource.Manual);

		var tomatoes = ledger.Items.Values.Should().ContainSingle().Subject;
		tomatoes.OnList.Should().Be(Amount.From(750));
		tomatoes.ItemName.Should().Be(N("Tomaten"));
	}

	[Fact]
	public void MarkRemainingBought_ItemBoughtElsewhereBefore_BuysTheNewEntry()
	{
		var ledger = Domain.ShoppingLedger.ShoppingLedger.Create(Owner("user-123"));
		ledger.MarkBought(N("Milk"), Q(3, "L"));
		ledger.AddItem(N("Milk"), Q(1, "L"), ItemSource.Manual);

		ledger.MarkRemainingBought(N("Milk"), Unit.From("L"));

		ledger.Items.Values.Single().AtHome.Should().Be(Amount.From(4));
	}

	[Fact]
	public void RevertListPurchases_ItemBoughtBefore_KeepsTheEarlierPurchase()
	{
		var ledger = Domain.ShoppingLedger.ShoppingLedger.Create(Owner("user-123"));
		ledger.AddItem(N("Milk"), Q(2, "L"), ItemSource.Manual);
		ledger.MarkRemainingBought(N("Milk"), Unit.From("L"));
		ledger.AddItem(N("Milk"), Q(1, "L"), ItemSource.Manual);
		ledger.MarkRemainingBought(N("Milk"), Unit.From("L"));

		ledger.RevertListPurchases(N("Milk"), Unit.From("L"));

		var milk = ledger.Items.Values.Single();
		milk.AtHome.Should().Be(Amount.From(2));
		milk.Remaining.Should().Be(1);
	}

	[Theory]
	[InlineData(1, 1, 5)]
	[InlineData(2, 0, 5)]
	[InlineData(3, 0, 4)]
	public void RemoveItem_OpenEntry_TakesFromTheStockOnlyWhatExceedsIt(int removed, int onList, int atHome)
	{
		var ledger = Domain.ShoppingLedger.ShoppingLedger.Create(Owner("user-123"));
		ledger.AddAsAtHome(N("Milk"), Q(5, "L"));
		ledger.AddItem(N("Milk"), Q(2, "L"), ItemSource.Manual);

		ledger.RemoveItem(N("Milk"), Q(removed, "L"));

		var milk = ledger.Items.Values.Single();
		milk.OnList.Should().Be(Amount.From(onList));
		milk.AtHome.Should().Be(Amount.From(atHome));
	}
}
