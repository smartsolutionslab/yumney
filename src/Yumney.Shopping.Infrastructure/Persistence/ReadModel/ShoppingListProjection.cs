using Microsoft.EntityFrameworkCore;
using SmartSolutionsLab.Yumney.Shared.Events;
using SmartSolutionsLab.Yumney.Shared.Persistence;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.EventStore.Events;

namespace SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.ReadModel;

/// <summary>
/// Async projection handler for the <c>ShoppingList</c> aggregate. Maintains
/// the rows behind the overview of lists.
///
/// Every event type has its own queue, so events overtake each other. An event
/// therefore only says that a list changed; its rows are copied from the list
/// as the event store knows it. Order, redelivery and parallel instances do not
/// matter, and a wrong row heals with the list's next event.
/// </summary>
/// <param name="context">Shopping database; the same one <paramref name="lists"/> reads from, so both share the inbox transaction.</param>
/// <param name="lists">Loads the list with every stored event applied.</param>
/// <param name="timeProvider">Clock for the read model's timestamps.</param>
public sealed class ShoppingListProjection(ShoppingDbContext context, IShoppingListEventStore lists, TimeProvider timeProvider)
	: IModuleEventHandler<ShoppingListCreatedModuleEvent>,
	  IModuleEventHandler<ListItemAddedModuleEvent>,
	  IModuleEventHandler<ListItemCheckedModuleEvent>,
	  IModuleEventHandler<ListItemUncheckedModuleEvent>,
	  IModuleEventHandler<ListItemCategoryChangedModuleEvent>,
	  IModuleEventHandler<AllItemsCheckedModuleEvent>,
	  IModuleEventHandler<AllItemsUncheckedModuleEvent>,
	  IModuleEventHandler<RecipeReferenceClearedModuleEvent>
{
#pragma warning disable SA1311
	private static readonly RowIdentity<ShoppingListSummaryReadItem> summaryIdentity =
		new(row => row.Id, (stored, computed) => computed.LastUpdated = stored.LastUpdated);

	private static readonly RowIdentity<ShoppingListItemReadItem> itemIdentity =
		new(row => row.Id, (stored, computed) => (computed.CreatedAt, computed.LastUpdated) = (stored.CreatedAt, stored.LastUpdated));
#pragma warning restore SA1311

	public Task HandleAsync(ShoppingListCreatedModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		RebuildAsync(moduleEvent.AggregateId, cancellationToken);

	public Task HandleAsync(ListItemAddedModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		RebuildAsync(moduleEvent.AggregateId, cancellationToken);

	public Task HandleAsync(ListItemCheckedModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		RebuildAsync(moduleEvent.AggregateId, cancellationToken);

	public Task HandleAsync(ListItemUncheckedModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		RebuildAsync(moduleEvent.AggregateId, cancellationToken);

	public Task HandleAsync(ListItemCategoryChangedModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		RebuildAsync(moduleEvent.AggregateId, cancellationToken);

	public Task HandleAsync(AllItemsCheckedModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		RebuildAsync(moduleEvent.AggregateId, cancellationToken);

	public Task HandleAsync(AllItemsUncheckedModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		RebuildAsync(moduleEvent.AggregateId, cancellationToken);

	public Task HandleAsync(RecipeReferenceClearedModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		RebuildAsync(moduleEvent.AggregateId, cancellationToken);

	private async Task RebuildAsync(Guid listId, CancellationToken cancellationToken)
	{
		await context.LockProjectionAsync(ProjectionScopes.ShoppingList(listId), cancellationToken);

		var list = await lists.FindAsync(ShoppingListIdentifier.From(listId), cancellationToken);
		var storedSummaries = await context.Set<ShoppingListSummaryReadItem>()
			.Where(row => row.Id == listId)
			.ToListAsync(cancellationToken);
		var storedItems = await context.Set<ShoppingListItemReadItem>()
			.Where(row => row.ListId == listId)
			.ToListAsync(cancellationToken);

		context.SyncRows(storedSummaries, list is null ? [] : [list.ToSummaryRow()], summaryIdentity);
		context.SyncRows(storedItems, list?.ToItemRows() ?? [], itemIdentity);
		context.StampChangedRows(timeProvider.GetUtcNow().UtcDateTime);
		await context.SaveChangesAsync(cancellationToken);
	}
}
