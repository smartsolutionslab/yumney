using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SmartSolutionsLab.Yumney.Integration.Tests.Fixtures;
using SmartSolutionsLab.Yumney.Shared.Events;
using SmartSolutionsLab.Yumney.Shared.Persistence;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList.Events;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.EventStore;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.EventStore.Events;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.ReadModel;
using Wolverine.EntityFrameworkCore;
using Xunit;

namespace SmartSolutionsLab.Yumney.Integration.Tests.Shopping.ReadModel;

[Collection(AspireCollection.Name)]
public class ShoppingListProjectionTests(AspireFixture fixture) : IAsyncLifetime
{
	private readonly OwnerIdentifier owner = OwnerIdentifier.From($"listproj-{Guid.NewGuid():N}");

	public Task InitializeAsync() => Task.CompletedTask;

	public Task DisposeAsync() => fixture.ResetShoppingListEventStoreAsync(owner);

	[Fact]
	public async Task Delivery_AllEventsAtOnceInWrongOrder_EndsInTheListsState()
	{
		var list = ShoppingList.Create(
			ShoppingListTitle.From("Weekly Groceries"),
			owner,
			[ShoppingListItem.Create(ItemName.From("Flour"), null), ShoppingListItem.Create(ItemName.From("Salt"), null)]);
		var (listId, flour) = (list.Identifier.Value, list.Items[0].Id);
		list.CheckOffItem(flour).UncheckItem(flour);
		await using (var context = await fixture.CreateShoppingDbContextAsync())
		{
			await StoreOf(context).SaveAsync(list);
		}

		ListItemCheckedModuleEvent itemChecked = new(owner.Value, listId, new ListItemChecked(flour));
		ListItemUncheckedModuleEvent itemUnchecked = new(owner.Value, listId, new ListItemUnchecked(flour));

		await Task.WhenAll(
			ThroughInboxAsync((projection, ct) => projection.HandleAsync(itemUnchecked, ct)),
			ThroughInboxAsync((projection, ct) => projection.HandleAsync(itemChecked, ct)),
			ThroughInboxAsync((projection, ct) => projection.HandleAsync(itemUnchecked, ct)),
			ThroughInboxAsync((projection, ct) => projection.HandleAsync(itemChecked, ct)));

		await using var verify = await fixture.CreateShoppingDbContextAsync();
		(await verify.Set<ShoppingListSummaryReadItem>().SingleAsync(row => row.Id == listId)).ItemCount.Should().Be(2);
		var items = await verify.Set<ShoppingListItemReadItem>().Where(row => row.ListId == listId).ToListAsync();
		items.Should().HaveCount(2).And.OnlyContain(item => !item.IsChecked);
	}

	private static ShoppingListEventStore StoreOf(ShoppingDbContext context) => new(
		context,
		Substitute.For<IEventBus>(),
		Substitute.For<IDbContextOutbox<ShoppingDbContext>>(),
		NullLogger<ShoppingListEventStore>.Instance);

	private async Task ThroughInboxAsync(Func<ShoppingListProjection, CancellationToken, Task> deliver)
	{
		await using var context = await fixture.CreateShoppingDbContextAsync();
		ShoppingListProjection projection = new(context, StoreOf(context), TimeProvider.System);
		var outcome = await new InboxStore<ShoppingDbContext>(context)
			.TryProcessAsync(Guid.CreateVersion7(), nameof(ShoppingListProjectionTests), ct => deliver(projection, ct));
		outcome.Should().Be(InboxOutcome.Processed);
	}
}
