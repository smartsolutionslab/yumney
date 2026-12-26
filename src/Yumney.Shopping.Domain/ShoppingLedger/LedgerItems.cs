using System.Collections.ObjectModel;
using SmartSolutionsLab.Yumney.Shared.Abstractions;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger.Events;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;

namespace SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger;

/// <summary>
/// The state of every item, worked out event by event. The ledger and its
/// projections share it, so what the user sees and what a command does agree.
/// </summary>
public sealed class LedgerItems
{
	private readonly Dictionary<string, ShoppingItemState> items = new(StringComparer.OrdinalIgnoreCase);

	// Read-only view of the live store: callers can't mutate it, and the
	// states themselves are immutable records.
	public IReadOnlyDictionary<string, ShoppingItemState> All => new ReadOnlyDictionary<string, ShoppingItemState>(items);

	public ShoppingItemState? Find(ItemName itemName, Unit? unit) => items.GetValueOrDefault(ShoppingItemState.KeyFor(itemName, unit));

	/// <summary>Applies a ledger event.</summary>
	/// <param name="domainEvent">The next event of the ledger.</param>
	/// <returns>The change, or null when the event does not change an item's amounts.</returns>
	public ItemChange? Apply(IDomainEvent domainEvent) => domainEvent switch
	{
		ShoppingItemAdded added => Update(added.ItemName, added.Quantity, item => item.PutOnList(added.ItemName, added.Quantity.Amount)),
		ShoppingItemQuantityAdjusted adjusted => Update(adjusted.ItemName, adjusted.NewQuantity, item => item.Adjusted(adjusted.NewQuantity.Amount)),
		ShoppingItemBought bought => Update(bought.ItemName, bought.Quantity, item => item.Purchased(bought.Quantity.Amount)),
		ShoppingItemAddedAsAtHome atHome => Update(atHome.ItemName, atHome.Quantity, item => item.Stocked(atHome.Quantity.Amount)),
		ShoppingItemUndoBought undone => Update(undone.ItemName, undone.Quantity, item => item.PurchaseReverted(undone.Quantity.Amount)),
		ShoppingItemConsumed consumed => Update(consumed.ItemName, consumed.Quantity, item => item.UsedUp(consumed.Quantity.Amount)),
		ShoppingItemRemoved removed => Update(removed.ItemName, removed.Quantity, item => item.TakenOff(removed.Quantity.Amount)),
		_ => null,
	};

	private ItemChange Update(ItemName itemName, Quantity quantity, Func<ShoppingItemState, ShoppingItemState> change)
	{
		var before = Find(itemName, quantity.Unit) ?? new ShoppingItemState { ItemName = itemName, Unit = quantity.Unit };
		var after = change(before);
		items[after.GroupKey] = after;
		return new ItemChange(before, after);
	}
}
