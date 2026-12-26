using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SmartSolutionsLab.Yumney.Shared.Quantities;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger.Events;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.ReadModel;
using Xunit;

namespace SmartSolutionsLab.Yumney.Shopping.Infrastructure.Tests.Persistence.ReadModel;

public class IngredientBalanceProjectionHandlerTests
{
	private const string OwnerId = LedgerProjectionScenario.OwnerId;

	private static readonly DateTime Yesterday = new(2026, 4, 30, 10, 0, 0, DateTimeKind.Utc);

	[Fact]
	public async Task Bought_NewItem_CreatesRowWithBoughtTotal()
	{
		await using var context = CreateContext();
		var ledger = new LedgerProjectionScenario(context);
		var domainEvent = new ShoppingItemBought(ItemName.From("Milk"), Quantity.Of(Amount.From(2), Unit.From("l")));

		await ledger.HappensAsync(domainEvent);

		var row = await context.Set<IngredientBalanceReadItem>().SingleAsync();
		row.OwnerId.Should().Be(OwnerId);
		row.ItemName.Should().Be("Milk");
		row.Unit.Should().Be("l");
		row.BoughtTotal.Should().Be(2);
		row.AtHome.Should().Be(2);
	}

	[Fact]
	public async Task Bought_SetsLastBoughtAtToWhenItHappened()
	{
		await using var context = CreateContext();
		var ledger = new LedgerProjectionScenario(context);
		var domainEvent = new ShoppingItemBought(ItemName.From("Milk"), Quantity.Of(Amount.From(1), Unit.From("l"))) { OccurredOn = Yesterday };

		await ledger.HappensAsync(domainEvent);

		var row = await context.Set<IngredientBalanceReadItem>().SingleAsync();
		row.LastBoughtAt.Should().Be(Yesterday);
	}

	[Fact]
	public async Task AddedAsAtHome_SetsLastBoughtAt()
	{
		await using var context = CreateContext();
		var ledger = new LedgerProjectionScenario(context);
		var domainEvent = new ShoppingItemAddedAsAtHome(ItemName.From("Butter"), Quantity.Of(Amount.From(250), Unit.From("g"))) { OccurredOn = Yesterday };

		await ledger.HappensAsync(domainEvent);

		var row = await context.Set<IngredientBalanceReadItem>().SingleAsync();
		row.LastBoughtAt.Should().Be(Yesterday);
	}

	[Fact]
	public async Task Consumed_DoesNotChangeLastBoughtAt()
	{
		await using var context = CreateContext();
		var ledger = new LedgerProjectionScenario(context);
		await ledger.HappensAsync(new ShoppingItemBought(ItemName.From("Milk"), Quantity.Of(Amount.From(2), Unit.From("l"))));
		var firstBoughtAt = (await context.Set<IngredientBalanceReadItem>().SingleAsync()).LastBoughtAt;

		await ledger.HappensAsync(new ShoppingItemConsumed(ItemName.From("Milk"), Quantity.Of(Amount.From(1), Unit.From("l")), ItemSource.From("meal-plan")));

		var row = await context.Set<IngredientBalanceReadItem>().SingleAsync();
		row.LastBoughtAt.Should().Be(firstBoughtAt);
	}

	[Fact]
	public async Task Consumed_AfterBought_DecrementsAtHome()
	{
		await using var context = CreateContext();
		var ledger = new LedgerProjectionScenario(context);
		var bought = new ShoppingItemBought(ItemName.From("Milk"), Quantity.Of(Amount.From(5), Unit.From("l")));
		var consumed = new ShoppingItemConsumed(ItemName.From("Milk"), Quantity.Of(Amount.From(1), Unit.From("l")), ItemSource.From("meal-plan"));

		await ledger.HappensAsync(bought);
		await ledger.HappensAsync(consumed);

		var row = await context.Set<IngredientBalanceReadItem>().SingleAsync();
		row.BoughtTotal.Should().Be(5);
		row.ConsumedTotal.Should().Be(1);
		row.AtHome.Should().Be(4);
	}

	[Fact]
	public async Task Removed_AfterBought_DecrementsAtHome()
	{
		await using var context = CreateContext();
		var ledger = new LedgerProjectionScenario(context);
		var bought = new ShoppingItemBought(ItemName.From("Eggs"), Quantity.Of(Amount.From(12), null));
		var removed = new ShoppingItemRemoved(ItemName.From("Eggs"), Quantity.Of(Amount.From(2), null), null);

		await ledger.HappensAsync(bought);
		await ledger.HappensAsync(removed);

		var row = await context.Set<IngredientBalanceReadItem>().SingleAsync();
		row.AtHome.Should().Be(10);
	}

	[Fact]
	public async Task Removed_WhileStillToBuy_LeavesTheStockAlone()
	{
		await using var context = CreateContext();
		var ledger = new LedgerProjectionScenario(context);
		var eggs = Quantity.Of(Amount.From(12), null);
		await ledger.HappensAsync(new ShoppingItemBought(ItemName.From("Eggs"), eggs));
		await ledger.HappensAsync(new ShoppingItemAdded(ItemName.From("Eggs"), eggs, ItemSource.Manual));

		await ledger.HappensAsync(new ShoppingItemRemoved(ItemName.From("Eggs"), eggs, null));

		(await context.Set<IngredientBalanceReadItem>().SingleAsync()).AtHome.Should().Be(12);
	}

	[Fact]
	public async Task UndoBought_DecrementsBoughtTotal()
	{
		await using var context = CreateContext();
		var ledger = new LedgerProjectionScenario(context);
		var bought = new ShoppingItemBought(ItemName.From("Bread"), Quantity.Of(Amount.From(3), null));
		var undo = new ShoppingItemUndoBought(ItemName.From("Bread"), Quantity.Of(Amount.From(1), null));

		await ledger.HappensAsync(bought);
		await ledger.HappensAsync(undo);

		var row = await context.Set<IngredientBalanceReadItem>().SingleAsync();
		row.BoughtTotal.Should().Be(2);
		row.AtHome.Should().Be(2);
	}

	[Fact]
	public async Task AddedAsAtHome_IncrementsBoughtTotal()
	{
		await using var context = CreateContext();
		var ledger = new LedgerProjectionScenario(context);
		var atHome = new ShoppingItemAddedAsAtHome(ItemName.From("Butter"), Quantity.Of(Amount.From(250), Unit.From("g")));

		await ledger.HappensAsync(atHome);

		var row = await context.Set<IngredientBalanceReadItem>().SingleAsync();
		row.BoughtTotal.Should().Be(250);
		row.AtHome.Should().Be(250);
	}

	[Fact]
	public async Task UndoBought_NeverNegative()
	{
		await using var context = CreateContext();
		var ledger = new LedgerProjectionScenario(context);
		var undo = new ShoppingItemUndoBought(ItemName.From("Milk"), Quantity.Of(Amount.From(10), Unit.From("l")));

		await ledger.HappensAsync(undo);

		var row = await context.Set<IngredientBalanceReadItem>().SingleAsync();
		row.BoughtTotal.Should().Be(0);
		row.AtHome.Should().Be(0);
	}

	[Fact]
	public async Task ConsumedExceedsBought_AtHomeClampedToZero()
	{
		await using var context = CreateContext();
		var ledger = new LedgerProjectionScenario(context);
		var bought = new ShoppingItemBought(ItemName.From("Apple"), Quantity.Of(Amount.From(2), null));
		var consumed = new ShoppingItemConsumed(ItemName.From("Apple"), Quantity.Of(Amount.From(5), null), ItemSource.From("meal-plan"));

		await ledger.HappensAsync(bought);
		await ledger.HappensAsync(consumed);

		var row = await context.Set<IngredientBalanceReadItem>().SingleAsync();
		row.AtHome.Should().Be(0);
	}

	[Fact]
	public async Task SameNameDifferentUnits_KeepsRowsSeparate()
	{
		await using var context = CreateContext();
		var ledger = new LedgerProjectionScenario(context);
		var litres = new ShoppingItemBought(ItemName.From("Milk"), Quantity.Of(Amount.From(1), Unit.From("l")));
		var millis = new ShoppingItemBought(ItemName.From("Milk"), Quantity.Of(Amount.From(500), Unit.From("ml")));

		await ledger.HappensAsync(litres);
		await ledger.HappensAsync(millis);

		var rows = await context.Set<IngredientBalanceReadItem>().ToListAsync();
		rows.Should().HaveCount(2);
	}

	[Fact]
	public async Task MarkedAsFrozen_FlipsCategoryAndResetsClock()
	{
		await using var context = CreateContext();
		var ledger = new LedgerProjectionScenario(context);

		await ledger.HappensAsync(
			new ShoppingItemBought(ItemName.From("Chicken"), Quantity.Of(Amount.From(500), Unit.From("g"))) { OccurredOn = Yesterday });
		(await context.Set<IngredientBalanceReadItem>().SingleAsync()).Category.Should().Be(IngredientCategory.MeatFish.Value);

		var today = Yesterday.AddDays(1);
		await ledger.HappensAsync(new ShoppingItemMarkedAsFrozen(ItemName.From("Chicken"), Unit.From("g")) { OccurredOn = today });

		var row = await context.Set<IngredientBalanceReadItem>().SingleAsync();
		row.Category.Should().Be(IngredientCategory.Frozen.Value);
		row.LastBoughtAt.Should().Be(today);
	}

	[Fact]
	public async Task MarkedAsFrozen_NoMatchingRow_DoesNotCreateOne()
	{
		await using var context = CreateContext();
		var ledger = new LedgerProjectionScenario(context);

		await ledger.HappensAsync(new ShoppingItemMarkedAsFrozen(ItemName.From("Chicken"), Unit.From("g")));

		(await context.Set<IngredientBalanceReadItem>().AnyAsync()).Should().BeFalse();
	}

	[Fact]
	public async Task MarkedAsFrozen_DifferentUnit_NoUpdate()
	{
		await using var context = CreateContext();
		var ledger = new LedgerProjectionScenario(context);
		await ledger.HappensAsync(new ShoppingItemBought(ItemName.From("Chicken"), Quantity.Of(Amount.From(500), Unit.From("g"))));
		var originalCategory = (await context.Set<IngredientBalanceReadItem>().SingleAsync()).Category;

		// Freeze "kg" instead of "g" — different unit, same name → not a match.
		await ledger.HappensAsync(new ShoppingItemMarkedAsFrozen(ItemName.From("Chicken"), Unit.From("kg")));

		(await context.Set<IngredientBalanceReadItem>().SingleAsync()).Category.Should().Be(originalCategory);
	}

	[Fact]
	public async Task BoughtInGermanConsumedInEnglish_LandOnTheSameRow()
	{
		await using var context = CreateContext();
		var ledger = new LedgerProjectionScenario(context);
		var bought = new ShoppingItemBought(ItemName.From("Tomaten"), Quantity.Of(Amount.From(500), Unit.From("g")));
		var consumed = new ShoppingItemConsumed(ItemName.From("tomatoes"), Quantity.Of(Amount.From(200), Unit.From("g")), ItemSource.From("meal-plan"));

		await ledger.HappensAsync(bought);
		await ledger.HappensAsync(consumed);

		var row = await context.Set<IngredientBalanceReadItem>().SingleAsync();
		row.Should().BeEquivalentTo(new { ItemName = "Tomaten", NameKey = "tomato", AtHome = 300m });
	}

	[Fact]
	public async Task Bought_UnknownItem_IsKeyedByItsOwnName()
	{
		await using var context = CreateContext();
		var ledger = new LedgerProjectionScenario(context);
		var bought = new ShoppingItemBought(ItemName.From("Omas  Spezialmischung"), Quantity.Of(Amount.From(1), null));

		await ledger.HappensAsync(bought);

		(await context.Set<IngredientBalanceReadItem>().SingleAsync()).NameKey.Should().Be("omas spezialmischung");
	}

	private static ShoppingDbContext CreateContext()
	{
		var options = new DbContextOptionsBuilder<ShoppingDbContext>()
			.UseInMemoryDatabase($"projection-{Guid.NewGuid()}")
			.Options;
		return new ShoppingDbContext(options);
	}
}
