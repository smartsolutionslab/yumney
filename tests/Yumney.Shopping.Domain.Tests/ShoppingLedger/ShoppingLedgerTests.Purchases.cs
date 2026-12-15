using FluentAssertions;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger.Events;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;
using Xunit;

namespace SmartSolutionsLab.Yumney.Shopping.Domain.Tests.ShoppingLedger;

#pragma warning disable SA1601
public partial class ShoppingLedgerTests
#pragma warning restore SA1601
{
	[Fact]
	public void MarkBought_SameFoodInAnotherLanguage_AddsToTheSameStock()
	{
		var ledger = Domain.ShoppingLedger.ShoppingLedger.Create(Owner("user-123"));

		ledger.MarkBought(N("Tomaten"), Q(500, "g"));
		ledger.MarkBought(N("tomatoes"), Q(250, "g"));

		ledger.Items.Values.Should().ContainSingle()
			.Which.Bought.Should().Be(Amount.From(750));
	}

	[Fact]
	public void RevertPurchase_AfterPurchase_TakesItBack()
	{
		var ledger = Domain.ShoppingLedger.ShoppingLedger.Create(Owner("user-123"));
		ledger.MarkBought(N("Milk"), Q(2, "L"));

		ledger.RevertPurchase(N("Milk"), Q(2, "L"));

		ledger.Items.Values.Single().Bought.Should().Be(Amount.From(0));
	}

	[Fact]
	public void RevertPurchase_MoreThanBought_TakesBackOnlyWhatWasBought()
	{
		var ledger = Domain.ShoppingLedger.ShoppingLedger.Create(Owner("user-123"));
		ledger.MarkBought(N("Milk"), Q(1, "L"));

		ledger.RevertPurchase(N("Milk"), Q(3, "L"));

		ledger.UncommittedEvents.OfType<ShoppingItemUndoBought>().Single().Quantity.Should().Be(Q(1, "L"));
	}

	[Fact]
	public void RevertPurchase_NothingBought_RaisesNoEvent()
	{
		var ledger = Domain.ShoppingLedger.ShoppingLedger.Create(Owner("user-123"));

		ledger.RevertPurchase(N("Milk"), Q(1, "L"));

		ledger.UncommittedEvents.Should().BeEmpty();
	}
}
