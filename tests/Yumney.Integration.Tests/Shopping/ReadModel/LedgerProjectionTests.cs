using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SmartSolutionsLab.Yumney.Integration.Tests.Fixtures;
using SmartSolutionsLab.Yumney.Shared.Events;
using SmartSolutionsLab.Yumney.Shared.Persistence;
using SmartSolutionsLab.Yumney.Shopping.Application.Foods;
using SmartSolutionsLab.Yumney.Shopping.Application.Interfaces;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger.Events;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.EventStore;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.EventStore.Events;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.Foods;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.ReadModel;
using Wolverine.EntityFrameworkCore;
using Xunit;

namespace SmartSolutionsLab.Yumney.Integration.Tests.Shopping.ReadModel;

/// <summary>What the in-memory unit tests cannot show: the lock, jsonb and timestamps of a real PostgreSQL.</summary>
/// <param name="fixture">Shared Aspire host with the shopping database.</param>
[Collection(AspireCollection.Name)]
public class LedgerProjectionTests(AspireFixture fixture) : IAsyncLifetime
{
	private static readonly ItemName Milk = ItemName.From("Milk");
	private static readonly Quantity OneLitre = Quantity.Of(Amount.From(1), Unit.From("l"));

	private readonly OwnerIdentifier owner = OwnerIdentifier.From($"ledgerproj-{Guid.NewGuid():N}");

	public Task InitializeAsync() => Task.CompletedTask;

	public async Task DisposeAsync()
	{
		await fixture.ResetShoppingEventStoreAsync(owner);
		await using var context = await fixture.CreateShoppingDbContextAsync();
		await context.Set<ShoppingLedgerReadItem>().Where(row => row.OwnerId == owner.Value).ExecuteDeleteAsync();
		await context.Set<IngredientBalanceReadItem>().Where(row => row.OwnerId == owner.Value).ExecuteDeleteAsync();
	}

	[Fact]
	public async Task Delivery_AllEventsAtOnceInWrongOrder_EndsInTheLedgersState()
	{
		await SaveAsync(ledger => ledger
			.AddItem(Milk, OneLitre, ItemSource.Manual)
			.MarkBought(Milk, OneLitre)
			.UndoBought(Milk, OneLitre)
			.AddItem(Milk, OneLitre, ItemSource.Manual));

		await Task.WhenAll(
			DeliverUndoneAsync(),
			DeliverAddedAsync(),
			DeliverBoughtAsync(),
			DeliverAddedAsync(),
			DeliverUndoneAsync(),
			DeliverBoughtAsync());

		await using var context = await fixture.CreateShoppingDbContextAsync();
		var onList = await context.Set<ShoppingLedgerReadItem>().SingleAsync(row => row.OwnerId == owner.Value);
		onList.TotalQuantity.Should().Be(2);
		onList.IsBought.Should().BeFalse();
		var atHome = await context.Set<IngredientBalanceReadItem>().SingleAsync(row => row.OwnerId == owner.Value);
		atHome.AtHome.Should().Be(0);
	}

	[Fact]
	public async Task Delivery_NothingChanged_DoesNotRewriteTheRow()
	{
		await SaveAsync(ledger => ledger.AddItem(Milk, OneLitre, ItemSource.Manual).MarkBought(Milk, OneLitre));
		await DeliverBoughtAsync();
		var before = await RowVersionsAsync();

		await DeliverBoughtAsync();

		before.Should().HaveCount(2);
		(await RowVersionsAsync()).Should().Equal(before);
	}

	private static IngredientBalanceProjectionHandler Pantry(ShoppingDbContext context) => new(context, CatalogOnlyFoods(context));

	private static FoodResolver CatalogOnlyFoods(ShoppingDbContext context)
	{
		var interpreter = Substitute.For<IFoodInterpreter>();
		interpreter.InterpretAsync(Arg.Any<IReadOnlyCollection<ItemName>>(), Arg.Any<CancellationToken>())
			.Returns(new Dictionary<ItemName, ResolvedFood>());
		return new FoodResolver(new FoodAliasRepository(context, TimeProvider.System), interpreter);
	}

	private Task DeliverAddedAsync()
	{
		ShoppingItemAddedModuleEvent moduleEvent = new(owner.Value, new ShoppingItemAdded(Milk, OneLitre, ItemSource.Manual));
		return ThroughInboxAsync((context, ct) => new ShoppingLedgerProjectionHandler(context).HandleAsync(moduleEvent, ct));
	}

	private async Task DeliverBoughtAsync()
	{
		ShoppingItemBoughtModuleEvent moduleEvent = new(owner.Value, new ShoppingItemBought(Milk, OneLitre));
		await ThroughInboxAsync((context, ct) => new ShoppingLedgerProjectionHandler(context).HandleAsync(moduleEvent, ct));
		await ThroughInboxAsync((context, ct) => Pantry(context).HandleAsync(moduleEvent, ct));
	}

	private async Task DeliverUndoneAsync()
	{
		ShoppingItemUndoBoughtModuleEvent moduleEvent = new(owner.Value, new ShoppingItemUndoBought(Milk, OneLitre));
		await ThroughInboxAsync((context, ct) => new ShoppingLedgerProjectionHandler(context).HandleAsync(moduleEvent, ct));
		await ThroughInboxAsync((context, ct) => Pantry(context).HandleAsync(moduleEvent, ct));
	}

	private async Task ThroughInboxAsync(Func<ShoppingDbContext, CancellationToken, Task> handler)
	{
		await using var context = await fixture.CreateShoppingDbContextAsync();
		var outcome = await new InboxStore<ShoppingDbContext>(context)
			.TryProcessAsync(Guid.CreateVersion7(), nameof(LedgerProjectionTests), ct => handler(context, ct));
		outcome.Should().Be(InboxOutcome.Processed);
	}

	private async Task SaveAsync(Action<ShoppingLedger> act)
	{
		await using var context = await fixture.CreateShoppingDbContextAsync();
		var outbox = Substitute.For<IDbContextOutbox<ShoppingDbContext>>();
		ShoppingEventStore store = new(context, Substitute.For<IEventBus>(), outbox, NullLogger<ShoppingEventStore>.Instance);
		var ledger = ShoppingLedger.Create(owner);
		act(ledger);
		await store.SaveAsync(ledger);
	}

	// PostgreSQL gives a row a new xmin whenever it is written.
	private async Task<List<string>> RowVersionsAsync()
	{
		await using var context = await fixture.CreateShoppingDbContextAsync();
		var ownerId = owner.Value;
		return await context.Database.SqlQuery<string>(
			$"""
			SELECT xmin::text AS "Value" FROM "ShoppingListReadItems" WHERE "OwnerId" = {ownerId}
			UNION ALL
			SELECT xmin::text AS "Value" FROM "IngredientBalanceReadItems" WHERE "OwnerId" = {ownerId}
			""").ToListAsync();
	}
}
