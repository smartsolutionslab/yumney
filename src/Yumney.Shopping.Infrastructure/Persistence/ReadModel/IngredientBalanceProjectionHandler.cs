using Microsoft.EntityFrameworkCore;
using SmartSolutionsLab.Yumney.Shared.Events;
using SmartSolutionsLab.Yumney.Shared.Persistence;
using SmartSolutionsLab.Yumney.Shopping.Application.Interfaces;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.EventStore.Events;

namespace SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.ReadModel;

/// <summary>
/// Async projection handler that maintains per-ingredient at-home balance rows
/// in <see cref="IngredientBalanceReadItem"/>.
///
/// Powers the <see cref="GetIngredientBalanceQuery"/> ("what's at home right now")
/// and is the data source for the "What Can I Cook?" feature (US-342).
///
/// Like <see cref="ShoppingLedgerProjectionHandler"/> it works the rows out from
/// the stored history (<see cref="PantryRows"/>), because events arrive in any order.
/// </summary>
/// <param name="context">Shopping database holding the ledger's events and the pantry rows.</param>
/// <param name="foods">Resolves item names to language-independent foods.</param>
public sealed class IngredientBalanceProjectionHandler(ShoppingDbContext context, IFoodResolver foods)
	: IModuleEventHandler<ShoppingItemBoughtModuleEvent>,
	  IModuleEventHandler<ShoppingItemConsumedModuleEvent>,
	  IModuleEventHandler<ShoppingItemRemovedModuleEvent>,
	  IModuleEventHandler<ShoppingItemUndoBoughtModuleEvent>,
	  IModuleEventHandler<ShoppingItemAddedAsAtHomeModuleEvent>,
	  IModuleEventHandler<ShoppingItemMarkedAsFrozenModuleEvent>
{
#pragma warning disable SA1311
	private static readonly RowIdentity<IngredientBalanceReadItem> identity =
		new(PantryRows.KeyOf, (stored, computed) => computed.Id = stored.Id);
#pragma warning restore SA1311

	public Task HandleAsync(ShoppingItemBoughtModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		RebuildAsync(moduleEvent.OwnerId, moduleEvent.Inner.ItemName, cancellationToken);

	public Task HandleAsync(ShoppingItemConsumedModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		RebuildAsync(moduleEvent.OwnerId, moduleEvent.Inner.ItemName, cancellationToken);

	public Task HandleAsync(ShoppingItemRemovedModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		RebuildAsync(moduleEvent.OwnerId, moduleEvent.Inner.ItemName, cancellationToken);

	public Task HandleAsync(ShoppingItemUndoBoughtModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		RebuildAsync(moduleEvent.OwnerId, moduleEvent.Inner.ItemName, cancellationToken);

	public Task HandleAsync(ShoppingItemAddedAsAtHomeModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		RebuildAsync(moduleEvent.OwnerId, moduleEvent.Inner.ItemName, cancellationToken);

	public Task HandleAsync(ShoppingItemMarkedAsFrozenModuleEvent moduleEvent, CancellationToken cancellationToken = default) =>
		RebuildAsync(moduleEvent.OwnerId, moduleEvent.Inner.ItemName, cancellationToken);

	private async Task RebuildAsync(string ownerId, ItemName changedItem, CancellationToken cancellationToken)
	{
		// May ask the model about a new name, so it happens before the lock. The
		// other names had their turn with their own events and are only looked up.
		await foods.ResolveAsync(changedItem, cancellationToken);

		await context.LockProjectionAsync(ProjectionScopes.Pantry(ownerId), cancellationToken);

		var history = await context.LoadLedgerHistoryAsync(ownerId, cancellationToken);
		var known = await foods.ResolveKnownAsync(PantryRows.NamesIn(history), cancellationToken);
		var stored = await context.Set<IngredientBalanceReadItem>()
			.Where(row => row.OwnerId == ownerId)
			.ToListAsync(cancellationToken);

		context.SyncRows(stored, PantryRows.From(ownerId, history, known), identity);
		await context.SaveChangesAsync(cancellationToken);
	}
}
