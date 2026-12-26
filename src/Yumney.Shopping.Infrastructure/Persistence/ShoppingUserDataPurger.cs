using Microsoft.EntityFrameworkCore;
using SmartSolutionsLab.Yumney.Shared.Persistence;
using SmartSolutionsLab.Yumney.Shared.Persistence.EventStore;
using SmartSolutionsLab.Yumney.Shopping.Application.Interfaces;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.ReadModel;

namespace SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence;

/// <summary>
/// EF-backed implementation of <see cref="IShoppingUserDataPurger"/>. Drains the
/// owner's two event streams (ShoppingList aggregates + Shopping aggregates) via
/// the shared <see cref="EventSourcedAggregateDraining"/> helper, then deletes
/// every owner-scoped read-model row. Runs in the inbox transaction and holds
/// the projection locks, so a projection that is still working on older events
/// cannot write the owner's rows back.
/// </summary>
/// <param name="context">The module's write-side database, which also maps the read-model tables.</param>
public sealed class ShoppingUserDataPurger(ShoppingDbContext context) : IShoppingUserDataPurger
{
	public async Task PurgeAsync(OwnerIdentifier owner, CancellationToken cancellationToken = default)
	{
		var ownerValue = owner.Value;

		await LockProjectionsAsync(ownerValue, cancellationToken);

		await context.ShoppingListAggregates.DrainOwnerAggregatesAsync(context.ShoppingListEvents, ownerValue, cancellationToken);
		await context.ShoppingAggregates.DrainOwnerAggregatesAsync(context.ShoppingEvents, ownerValue, cancellationToken);

		await context.Set<ShoppingListItemReadItem>()
			.Where(item => item.OwnerId == ownerValue)
			.ExecuteDeleteAsync(cancellationToken);

		await context.Set<ShoppingListSummaryReadItem>()
			.Where(summary => summary.OwnerId == ownerValue)
			.ExecuteDeleteAsync(cancellationToken);

		await context.Set<IngredientBalanceReadItem>()
			.Where(balance => balance.OwnerId == ownerValue)
			.ExecuteDeleteAsync(cancellationToken);

		await context.Set<ShoppingLedgerReadItem>()
			.Where(ledger => ledger.OwnerId == ownerValue)
			.ExecuteDeleteAsync(cancellationToken);
	}

	private async Task LockProjectionsAsync(string ownerId, CancellationToken cancellationToken)
	{
		var listIds = await context.ShoppingListAggregates
			.Where(metadata => metadata.OwnerId == ownerId)
			.Select(metadata => metadata.AggregateId)
			.ToListAsync(cancellationToken);

		await context.LockProjectionAsync(ProjectionScopes.MergedList(ownerId), cancellationToken);
		await context.LockProjectionAsync(ProjectionScopes.Pantry(ownerId), cancellationToken);
		foreach (var listId in listIds)
		{
			await context.LockProjectionAsync(ProjectionScopes.ShoppingList(listId), cancellationToken);
		}
	}
}
