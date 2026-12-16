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
	public void RevertAllPurchases_BoughtItem_TakesBackEverythingBought()
	{
		var ledger = Domain.ShoppingLedger.ShoppingLedger.Create(Owner("user-123"));
		ledger.AddItem(N("Milk"), Q(3, "L"), ItemSource.Manual);
		ledger.MarkRemainingBought(N("Milk"), Unit.From("L"));

		ledger.RevertAllPurchases(N("Milk"), Unit.From("L"));

		ledger.Items.Values.Single().Bought.Should().Be(Amount.From(0));
	}

	[Fact]
	public void RevertAllPurchases_NothingBought_RaisesNoEvent()
	{
		var ledger = Domain.ShoppingLedger.ShoppingLedger.Create(Owner("user-123"));
		ledger.AddItem(N("Milk"), Q(1, "L"), ItemSource.Manual);

		ledger.RevertAllPurchases(N("Milk"), Unit.From("L"));

		ledger.UncommittedEvents.OfType<ShoppingItemUndoBought>().Should().BeEmpty();
	}
}
