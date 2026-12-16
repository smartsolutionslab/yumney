using System.Globalization;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using SmartSolutionsLab.Yumney.Shared.Quantities;
using SmartSolutionsLab.Yumney.Shopping.Application.Foods;
using SmartSolutionsLab.Yumney.Shopping.Application.Interfaces;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger.Events;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.EventStore.Events;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.ReadModel;
using Xunit;

namespace SmartSolutionsLab.Yumney.Shopping.Infrastructure.Tests.Persistence.ReadModel;

public class IngredientBalanceProjectionHandlerTests
{
	private const string OwnerId = "user-1";

	private readonly TimeProvider timeProvider = TimeProvider.System;

	[Fact]
	public async Task Bought_NewItem_CreatesRowWithBoughtTotal()
	{
		await using var context = CreateContext();
		var handler = new IngredientBalanceProjectionHandler(context, CatalogOnlyFoods(), timeProvider);
		var domainEvent = new ShoppingItemBought(ItemName.From("Milk"), Quantity.Of(Amount.From(2), Unit.From("l")));

		await handler.HandleAsync(new ShoppingItemBoughtModuleEvent(OwnerId, domainEvent));

		var row = await context.Set<IngredientBalanceReadItem>().SingleAsync();
		row.OwnerId.Should().Be(OwnerId);
		row.ItemName.Should().Be("Milk");
		row.Unit.Should().Be("l");
		row.BoughtTotal.Should().Be(2);
		row.AtHome.Should().Be(2);
	}

	[Fact]
	public async Task Bought_SetsLastBoughtAtToProviderTime()
	{
		await using var context = CreateContext();
		var fakeTime = new FakeTimeProvider(DateTimeOffset.Parse("2026-04-30T10:00:00Z", CultureInfo.InvariantCulture));
		var handler = new IngredientBalanceProjectionHandler(context, CatalogOnlyFoods(), fakeTime);
		var domainEvent = new ShoppingItemBought(ItemName.From("Milk"), Quantity.Of(Amount.From(1), Unit.From("l")));

		await handler.HandleAsync(new ShoppingItemBoughtModuleEvent(OwnerId, domainEvent));

		var row = await context.Set<IngredientBalanceReadItem>().SingleAsync();
		row.LastBoughtAt.Should().Be(fakeTime.GetUtcNow().UtcDateTime);
	}

	[Fact]
	public async Task AddedAsAtHome_SetsLastBoughtAt()
	{
		await using var context = CreateContext();
		var handler = new IngredientBalanceProjectionHandler(context, CatalogOnlyFoods(), timeProvider);
		var before = DateTime.UtcNow;
		var domainEvent = new ShoppingItemAddedAsAtHome(ItemName.From("Butter"), Quantity.Of(Amount.From(250), Unit.From("g")));

		await handler.HandleAsync(new ShoppingItemAddedAsAtHomeModuleEvent(OwnerId, domainEvent));
		var after = DateTime.UtcNow;

		var row = await context.Set<IngredientBalanceReadItem>().SingleAsync();
		row.LastBoughtAt.Should().NotBeNull().And.BeOnOrAfter(before).And.BeOnOrBefore(after);
	}

	[Fact]
	public async Task Consumed_DoesNotChangeLastBoughtAt()
	{
		await using var context = CreateContext();
		var handler = new IngredientBalanceProjectionHandler(context, CatalogOnlyFoods(), timeProvider);
		await handler.HandleAsync(new ShoppingItemBoughtModuleEvent(
			OwnerId, new ShoppingItemBought(ItemName.From("Milk"), Quantity.Of(Amount.From(2), Unit.From("l")))));
		var firstBoughtAt = (await context.Set<IngredientBalanceReadItem>().SingleAsync()).LastBoughtAt;

		await handler.HandleAsync(new ShoppingItemConsumedModuleEvent(
			OwnerId, new ShoppingItemConsumed(ItemName.From("Milk"), Quantity.Of(Amount.From(1), Unit.From("l")), ItemSource.From("meal-plan"))));

		var row = await context.Set<IngredientBalanceReadItem>().SingleAsync();
		row.LastBoughtAt.Should().Be(firstBoughtAt);
	}

	[Fact]
	public async Task Consumed_AfterBought_DecrementsAtHome()
	{
		await using var context = CreateContext();
		var handler = new IngredientBalanceProjectionHandler(context, CatalogOnlyFoods(), timeProvider);
		var bought = new ShoppingItemBought(ItemName.From("Milk"), Quantity.Of(Amount.From(5), Unit.From("l")));
		var consumed = new ShoppingItemConsumed(ItemName.From("Milk"), Quantity.Of(Amount.From(1), Unit.From("l")), ItemSource.From("meal-plan"));

		await handler.HandleAsync(new ShoppingItemBoughtModuleEvent(OwnerId, bought));
		await handler.HandleAsync(new ShoppingItemConsumedModuleEvent(OwnerId, consumed));

		var row = await context.Set<IngredientBalanceReadItem>().SingleAsync();
		row.BoughtTotal.Should().Be(5);
		row.ConsumedTotal.Should().Be(1);
		row.AtHome.Should().Be(4);
	}

	[Fact]
	public async Task Removed_AfterBought_DecrementsAtHome()
	{
		await using var context = CreateContext();
		var handler = new IngredientBalanceProjectionHandler(context, CatalogOnlyFoods(), timeProvider);
		var bought = new ShoppingItemBought(ItemName.From("Eggs"), Quantity.Of(Amount.From(12), null));
		var removed = new ShoppingItemRemoved(ItemName.From("Eggs"), Quantity.Of(Amount.From(2), null), null);

		await handler.HandleAsync(new ShoppingItemBoughtModuleEvent(OwnerId, bought));
		await handler.HandleAsync(new ShoppingItemRemovedModuleEvent(OwnerId, removed));

		var row = await context.Set<IngredientBalanceReadItem>().SingleAsync();
		row.AtHome.Should().Be(10);
	}

	[Fact]
	public async Task UndoBought_DecrementsBoughtTotal()
	{
		await using var context = CreateContext();
		var handler = new IngredientBalanceProjectionHandler(context, CatalogOnlyFoods(), timeProvider);
		var bought = new ShoppingItemBought(ItemName.From("Bread"), Quantity.Of(Amount.From(3), null));
		var undo = new ShoppingItemUndoBought(ItemName.From("Bread"), Quantity.Of(Amount.From(1), null));

		await handler.HandleAsync(new ShoppingItemBoughtModuleEvent(OwnerId, bought));
		await handler.HandleAsync(new ShoppingItemUndoBoughtModuleEvent(OwnerId, undo));

		var row = await context.Set<IngredientBalanceReadItem>().SingleAsync();
		row.BoughtTotal.Should().Be(2);
		row.AtHome.Should().Be(2);
	}

	[Fact]
	public async Task AddedAsAtHome_IncrementsBoughtTotal()
	{
		await using var context = CreateContext();
		var handler = new IngredientBalanceProjectionHandler(context, CatalogOnlyFoods(), timeProvider);
		var atHome = new ShoppingItemAddedAsAtHome(ItemName.From("Butter"), Quantity.Of(Amount.From(250), Unit.From("g")));

		await handler.HandleAsync(new ShoppingItemAddedAsAtHomeModuleEvent(OwnerId, atHome));

		var row = await context.Set<IngredientBalanceReadItem>().SingleAsync();
		row.BoughtTotal.Should().Be(250);
		row.AtHome.Should().Be(250);
	}

	[Fact]
	public async Task UndoBought_NeverNegative()
	{
		await using var context = CreateContext();
		var handler = new IngredientBalanceProjectionHandler(context, CatalogOnlyFoods(), timeProvider);
		var undo = new ShoppingItemUndoBought(ItemName.From("Milk"), Quantity.Of(Amount.From(10), Unit.From("l")));

		await handler.HandleAsync(new ShoppingItemUndoBoughtModuleEvent(OwnerId, undo));

		var row = await context.Set<IngredientBalanceReadItem>().SingleAsync();
		row.BoughtTotal.Should().Be(0);
		row.AtHome.Should().Be(0);
	}

	[Fact]
	public async Task ConsumedExceedsBought_AtHomeClampedToZero()
	{
		await using var context = CreateContext();
		var handler = new IngredientBalanceProjectionHandler(context, CatalogOnlyFoods(), timeProvider);
		var bought = new ShoppingItemBought(ItemName.From("Apple"), Quantity.Of(Amount.From(2), null));
		var consumed = new ShoppingItemConsumed(ItemName.From("Apple"), Quantity.Of(Amount.From(5), null), ItemSource.From("meal-plan"));

		await handler.HandleAsync(new ShoppingItemBoughtModuleEvent(OwnerId, bought));
		await handler.HandleAsync(new ShoppingItemConsumedModuleEvent(OwnerId, consumed));

		var row = await context.Set<IngredientBalanceReadItem>().SingleAsync();
		row.AtHome.Should().Be(0);
	}

	[Fact]
	public async Task SameNameDifferentUnits_KeepsRowsSeparate()
	{
		await using var context = CreateContext();
		var handler = new IngredientBalanceProjectionHandler(context, CatalogOnlyFoods(), timeProvider);
		var litres = new ShoppingItemBought(ItemName.From("Milk"), Quantity.Of(Amount.From(1), Unit.From("l")));
		var millis = new ShoppingItemBought(ItemName.From("Milk"), Quantity.Of(Amount.From(500), Unit.From("ml")));

		await handler.HandleAsync(new ShoppingItemBoughtModuleEvent(OwnerId, litres));
		await handler.HandleAsync(new ShoppingItemBoughtModuleEvent(OwnerId, millis));

		var rows = await context.Set<IngredientBalanceReadItem>().ToListAsync();
		rows.Should().HaveCount(2);
	}

	[Fact]
	public async Task MarkedAsFrozen_FlipsCategoryAndResetsClock()
	{
		await using var context = CreateContext();
		var fakeTime = new FakeTimeProvider(DateTimeOffset.Parse("2026-04-30T10:00:00Z", CultureInfo.InvariantCulture));
		var handler = new IngredientBalanceProjectionHandler(context, CatalogOnlyFoods(), fakeTime);

		// First buy meat — projection sets category to meat-fish + clock to T0.
		await handler.HandleAsync(new ShoppingItemBoughtModuleEvent(
			OwnerId, new ShoppingItemBought(ItemName.From("Chicken"), Quantity.Of(Amount.From(500), Unit.From("g")))));
		var rowAfterBuy = await context.Set<IngredientBalanceReadItem>().SingleAsync();
		rowAfterBuy.Category.Should().Be(IngredientCategory.MeatFish.Value);
		var t0 = rowAfterBuy.LastBoughtAt!.Value;

		// Advance time and freeze.
		fakeTime.Advance(TimeSpan.FromDays(1));
		var t1 = fakeTime.GetUtcNow().UtcDateTime;
		await handler.HandleAsync(new ShoppingItemMarkedAsFrozenModuleEvent(
			OwnerId, new ShoppingItemMarkedAsFrozen(ItemName.From("Chicken"), Unit.From("g"))));

		var row = await context.Set<IngredientBalanceReadItem>().SingleAsync();
		row.Category.Should().Be(IngredientCategory.Frozen.Value);
		row.LastBoughtAt.Should().Be(t1).And.NotBe(t0);
	}

	[Fact]
	public async Task MarkedAsFrozen_NoMatchingRow_DoesNotCreateOne()
	{
		await using var context = CreateContext();
		var handler = new IngredientBalanceProjectionHandler(context, CatalogOnlyFoods(), timeProvider);

		await handler.HandleAsync(new ShoppingItemMarkedAsFrozenModuleEvent(
			OwnerId, new ShoppingItemMarkedAsFrozen(ItemName.From("Chicken"), Unit.From("g"))));

		(await context.Set<IngredientBalanceReadItem>().AnyAsync()).Should().BeFalse();
	}

	[Fact]
	public async Task MarkedAsFrozen_DifferentUnit_NoUpdate()
	{
		await using var context = CreateContext();
		var handler = new IngredientBalanceProjectionHandler(context, CatalogOnlyFoods(), timeProvider);
		await handler.HandleAsync(new ShoppingItemBoughtModuleEvent(
			OwnerId, new ShoppingItemBought(ItemName.From("Chicken"), Quantity.Of(Amount.From(500), Unit.From("g")))));
		var originalCategory = (await context.Set<IngredientBalanceReadItem>().SingleAsync()).Category;

		// Freeze "kg" instead of "g" — different unit, same name → not a match.
		await handler.HandleAsync(new ShoppingItemMarkedAsFrozenModuleEvent(
			OwnerId, new ShoppingItemMarkedAsFrozen(ItemName.From("Chicken"), Unit.From("kg"))));

		(await context.Set<IngredientBalanceReadItem>().SingleAsync()).Category.Should().Be(originalCategory);
	}

	[Fact]
	public async Task BoughtInGermanConsumedInEnglish_LandOnTheSameRow()
	{
		await using var context = CreateContext();
		var handler = new IngredientBalanceProjectionHandler(context, CatalogOnlyFoods(), timeProvider);
		var bought = new ShoppingItemBought(ItemName.From("Tomaten"), Quantity.Of(Amount.From(500), Unit.From("g")));
		var consumed = new ShoppingItemConsumed(ItemName.From("tomatoes"), Quantity.Of(Amount.From(200), Unit.From("g")), ItemSource.From("meal-plan"));

		await handler.HandleAsync(new ShoppingItemBoughtModuleEvent(OwnerId, bought));
		await handler.HandleAsync(new ShoppingItemConsumedModuleEvent(OwnerId, consumed));

		var row = await context.Set<IngredientBalanceReadItem>().SingleAsync();
		row.Should().BeEquivalentTo(new { ItemName = "Tomaten", NameKey = "tomato", AtHome = 300m });
	}

	[Fact]
	public async Task Bought_UnknownItem_IsKeyedByItsOwnName()
	{
		await using var context = CreateContext();
		var handler = new IngredientBalanceProjectionHandler(context, CatalogOnlyFoods(), timeProvider);
		var bought = new ShoppingItemBought(ItemName.From("Omas  Spezialmischung"), Quantity.Of(Amount.From(1), null));

		await handler.HandleAsync(new ShoppingItemBoughtModuleEvent(OwnerId, bought));

		(await context.Set<IngredientBalanceReadItem>().SingleAsync()).NameKey.Should().Be("omas spezialmischung");
	}

	private static FoodResolver CatalogOnlyFoods()
	{
		var aliases = Substitute.For<IFoodAliasRepository>();
		aliases.FindManyAsync(Arg.Any<IReadOnlyCollection<ItemName>>(), Arg.Any<CancellationToken>())
			.Returns(new Dictionary<ItemName, ResolvedFood>());
		var interpreter = Substitute.For<IFoodInterpreter>();
		interpreter.InterpretAsync(Arg.Any<IReadOnlyCollection<ItemName>>(), Arg.Any<CancellationToken>())
			.Returns(new Dictionary<ItemName, ResolvedFood>());
		return new FoodResolver(aliases, interpreter);
	}

	private static ShoppingDbContext CreateContext()
	{
		var options = new DbContextOptionsBuilder<ShoppingDbContext>()
			.UseInMemoryDatabase($"projection-{Guid.NewGuid()}")
			.Options;
		return new ShoppingDbContext(options);
	}
}
