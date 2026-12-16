using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;

namespace SmartSolutionsLab.Yumney.Shopping.Application.Common;

/// <summary>
/// Checking an item off a shopping list means it was bought, so it is now at
/// home; unchecking takes that back. Only items whose state actually changes
/// count, so checking an already checked item again buys it only once.
/// </summary>
public static class PurchaseTracking
{
	// The items a check or uncheck will change, captured before the list
	// applies it: list items are mutable and would already report the new state.
	public static IReadOnlyList<Purchase> PurchasesChangedBy(this IEnumerable<ShoppingListItem> items, bool isChecked) =>
		[
			.. items
				.Where(item => item.IsChecked != isChecked)
				.Select(item => new Purchase(item.Name, item.Quantity ?? DefaultQuantityResolver.Resolve(item.Name.Value, item.Category.Value))),
		];

	public static ShoppingLedger Record(this ShoppingLedger ledger, IReadOnlyList<Purchase> purchases, bool isChecked)
	{
		foreach (var (name, quantity) in purchases)
		{
			if (isChecked)
			{
				ledger.MarkBought(name, quantity);
			}
			else
			{
				ledger.RevertPurchase(name, quantity);
			}
		}

		return ledger;
	}
}
