using Microsoft.Extensions.DependencyInjection;
using SmartSolutionsLab.Yumney.Shopping.Application.Common;
using SmartSolutionsLab.Yumney.Shopping.Application.Interfaces;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;

namespace SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence;

/// <summary>
/// Saves the ledger in a fresh scope. The request scope's Wolverine outbox
/// is shared by both event stores and refuses new messages once the
/// shopping list's save has flushed it, so a ledger saved in the same scope
/// would persist its events but never publish them to the pantry projection.
/// </summary>
/// <param name="scopes">Creates the scope the ledger is saved in.</param>
public sealed class ScopedPurchaseRecorder(IServiceScopeFactory scopes) : IPurchaseRecorder
{
	public async Task RecordAsync(
		OwnerIdentifier owner,
		IReadOnlyList<Purchase> purchases,
		bool isChecked,
		CancellationToken cancellationToken = default)
	{
		if (purchases.Count == 0) return;

		await using var scope = scopes.CreateAsyncScope();
		var ledgers = scope.ServiceProvider.GetRequiredService<IShoppingEventStore>();

		var ledger = await ledgers.FindAsync(owner, cancellationToken) ?? ShoppingLedger.Create(owner);
		ledger.Record(purchases, isChecked);
		await ledgers.SaveAsync(ledger, cancellationToken);
	}
}
