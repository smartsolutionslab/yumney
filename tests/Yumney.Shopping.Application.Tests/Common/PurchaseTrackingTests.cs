using FluentAssertions;
using SmartSolutionsLab.Yumney.Shopping.Application.Common;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;
using SmartSolutionsLab.Yumney.TestBuilders.Shopping;
using Xunit;

namespace SmartSolutionsLab.Yumney.Shopping.Application.Tests.Common;

public class PurchaseTrackingTests
{
	[Fact]
	public void PurchasesChangedBy_CheckingUncheckedItem_IsAPurchase()
	{
		var list = ShoppingListTestData.CreateListWithItem("user-123", out _);

		var purchases = list.Items.PurchasesChangedBy(isChecked: true);

		purchases.Should().Equal(new Purchase(ItemName.From("Milk"), Quantity.Of(Amount.From(1), Unit.Liter)));
	}

	[Fact]
	public void PurchasesChangedBy_CheckingCheckedItem_IsNoPurchase()
	{
		var list = ShoppingListTestData.CreateListWithItem("user-123", out var itemId);
		list.CheckOffItem(itemId);

		list.Items.PurchasesChangedBy(isChecked: true).Should().BeEmpty();
	}

	[Fact]
	public void PurchasesChangedBy_ItemWithoutQuantity_UsesTheDefaultQuantity()
	{
		var list = ShoppingListBuilder.A().OwnedBy("user-123").WithItems([ShoppingListItemBuilder.A().Named("Salz").WithoutQuantity()]).Build();

		var purchases = list.Items.PurchasesChangedBy(isChecked: true);

		purchases.Single().Quantity.Should().Be(DefaultQuantityResolver.Resolve("Salz", "other"));
	}

	[Fact]
	public void Record_Checked_BooksThePurchase()
	{
		var ledger = ShoppingLedger.Create(OwnerIdentifier.From("user-123"));

		ledger.Record([new Purchase(ItemName.From("Milk"), Quantity.Of(Amount.From(2), Unit.Liter))], isChecked: true);

		ledger.Items.Values.Single().Bought.Should().Be(Amount.From(2));
	}

	[Fact]
	public void Record_Unchecked_TakesThePurchaseBack()
	{
		var milk = new Purchase(ItemName.From("Milk"), Quantity.Of(Amount.From(2), Unit.Liter));
		var ledger = ShoppingLedger.Create(OwnerIdentifier.From("user-123"));
		ledger.Record([milk], isChecked: true);

		ledger.Record([milk], isChecked: false);

		ledger.Items.Values.Single().Bought.Should().Be(Amount.From(0));
	}
}
