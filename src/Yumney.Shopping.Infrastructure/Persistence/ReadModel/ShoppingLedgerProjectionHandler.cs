using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using SmartSolutionsLab.Yumney.Shared.Events;
using SmartSolutionsLab.Yumney.Shared.Persistence;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.EventStore.Events;

namespace SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.ReadModel;

/// <summary>
/// Async projection handler for the <c>ShoppingLedger</c> aggregate. Maintains
/// the rows behind the merged shopping list.
///
/// Every event type has its own queue, so events overtake each other. An event
/// therefore only says that the owner's ledger changed; the rows are worked out
/// from the stored history (<see cref="MergedListRows"/>). Order, redelivery and
/// parallel instances do not matter, and a wrong row heals with the next event.
/// </summary>
/// <param name="context">Shopping database holding the ledger's events and its read model.</param>
public sealed class ShoppingLedgerProjectionHandler(ShoppingDbContext context)
	: IModuleEventHandler<ShoppingItemAddedModuleEvent>,
	  IModuleEventHandler<ShoppingItemBoughtModuleEvent>,
	  IModuleEventHandler<ShoppingItemRemovedModuleEvent>,
	  IModuleEventHandler<ShoppingItemQuantityAdjustedModuleEvent>,
	  IModuleEventHandler<ShoppingItemUndoBoughtModuleEvent>
{
#pragma warning disable SA1311
	private static readonly RowIdentity<ShoppingLedgerReadItem> identity = new(MergedListRows.KeyOf, KeepFromStored);
#pragma warning restore SA1311

	public Task HandleAsync(ShoppingItemAddedModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		RebuildAsync(moduleEvent.OwnerId, cancellationToken);

	public Task HandleAsync(ShoppingItemBoughtModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		RebuildAsync(moduleEvent.OwnerId, cancellationToken);

	public Task HandleAsync(ShoppingItemRemovedModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		RebuildAsync(moduleEvent.OwnerId, cancellationToken);

	public Task HandleAsync(ShoppingItemQuantityAdjustedModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		RebuildAsync(moduleEvent.OwnerId, cancellationToken);

	public Task HandleAsync(ShoppingItemUndoBoughtModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		RebuildAsync(moduleEvent.OwnerId, cancellationToken);

	// jsonb comes back formatted differently; the stored text is kept when it says the same.
	private static void KeepFromStored(ShoppingLedgerReadItem stored, ShoppingLedgerReadItem computed)
	{
		computed.Id = stored.Id;
		if (JsonNode.DeepEquals(JsonNode.Parse(stored.SourcesJson), JsonNode.Parse(computed.SourcesJson)))
		{
			computed.SourcesJson = stored.SourcesJson;
		}
	}

	private async Task RebuildAsync(string ownerId, CancellationToken cancellationToken)
	{
		await context.LockProjectionAsync(ProjectionScopes.MergedList(ownerId), cancellationToken);

		var history = await context.LoadLedgerHistoryAsync(ownerId, cancellationToken);
		var stored = await context.Set<ShoppingLedgerReadItem>()
			.Where(row => row.OwnerId == ownerId)
			.ToListAsync(cancellationToken);

		context.SyncRows(stored, MergedListRows.From(ownerId, history), identity);
		await context.SaveChangesAsync(cancellationToken);
	}
}
