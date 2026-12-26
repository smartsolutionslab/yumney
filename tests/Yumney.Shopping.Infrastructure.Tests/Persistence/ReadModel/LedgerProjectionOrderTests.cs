using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger.Events;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.ReadModel;
using Xunit;

namespace SmartSolutionsLab.Yumney.Shopping.Infrastructure.Tests.Persistence.ReadModel;

/// <summary>Every event type has its own queue, so the bus may deliver events in any order.</summary>
public class LedgerProjectionOrderTests
{
	private static readonly ItemName Milk = ItemName.From("Milk");
	private static readonly Quantity OneLitre = Quantity.Of(Amount.From(1), Unit.From("l"));

	private readonly ShoppingItemAdded added = new(Milk, OneLitre, ItemSource.Manual);
	private readonly ShoppingItemBought bought = new(Milk, OneLitre);
	private readonly ShoppingItemUndoBought undone = new(Milk, OneLitre);
	private readonly ShoppingItemRemoved removed = new(Milk, OneLitre, null);

	[Fact]
	public async Task Delivery_UndoOvertakesPurchase_ItemIsOpenAndNotAtHome()
	{
		await using var context = CreateContext();
		var ledger = new LedgerProjectionScenario(context);
		await ledger.StoreAsync(added, bought, undone);

		await ledger.DeliverAsync(added, undone, bought);

		(await context.Set<ShoppingLedgerReadItem>().SingleAsync()).IsBought.Should().BeFalse();
		(await context.Set<IngredientBalanceReadItem>().SingleAsync()).AtHome.Should().Be(0);
	}

	[Fact]
	public async Task Delivery_RemovalOvertakesAddition_ItemIsNotOnTheList()
	{
		await using var context = CreateContext();
		var ledger = new LedgerProjectionScenario(context);
		await ledger.StoreAsync(added, removed);

		await ledger.DeliverAsync(removed, added);

		(await context.Set<ShoppingLedgerReadItem>().AnyAsync()).Should().BeFalse();
	}

	[Fact]
	public async Task Delivery_SameEventTwice_CountsOnce()
	{
		await using var context = CreateContext();
		var ledger = new LedgerProjectionScenario(context);
		await ledger.StoreAsync(added, bought);

		await ledger.DeliverAsync(added, added, bought, bought);

		(await context.Set<ShoppingLedgerReadItem>().SingleAsync()).TotalQuantity.Should().Be(1);
		(await context.Set<IngredientBalanceReadItem>().SingleAsync()).AtHome.Should().Be(1);
	}

	[Fact]
	public async Task Delivery_RowIsWrong_HealsWithTheNextEvent()
	{
		await using var context = CreateContext();
		var ledger = new LedgerProjectionScenario(context);
		await ledger.StoreAsync(added, bought, undone);
		await ledger.DeliverAsync(undone);
		(await context.Set<IngredientBalanceReadItem>().SingleAsync()).BoughtTotal = 5;
		await context.SaveChangesAsync();

		await ledger.DeliverAsync(bought);

		(await context.Set<IngredientBalanceReadItem>().SingleAsync()).BoughtTotal.Should().Be(0);
	}

	[Fact]
	public async Task Delivery_LedgerIsGone_LeavesNoRows()
	{
		await using var context = CreateContext();
		var ledger = new LedgerProjectionScenario(context);

		await ledger.DeliverAsync(added, bought);

		(await context.Set<ShoppingLedgerReadItem>().AnyAsync()).Should().BeFalse();
		(await context.Set<IngredientBalanceReadItem>().AnyAsync()).Should().BeFalse();
	}

	private static ShoppingDbContext CreateContext() =>
		new(new DbContextOptionsBuilder<ShoppingDbContext>().UseInMemoryDatabase($"order-{Guid.NewGuid()}").Options);
}
