using SmartSolutionsLab.Yumney.Shared.Abstractions;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger.Events;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger.Rules;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;

namespace SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger;

public sealed class ShoppingLedger : EventSourcedAggregate<ShoppingLedgerIdentifier>
{
	private readonly LedgerItems items = new();

	public OwnerIdentifier OwnerId { get; private set; } = default!;

	public IReadOnlyDictionary<string, ShoppingItemState> Items => items.All;

	public bool IsInShoppingMode { get; private set; }

	public DateTime? ShoppingModeStartedAt { get; private set; }

	public int PendingChangesCount { get; private set; }

	private ShoppingLedger()
	{
		On<ShoppingItemAdded>(ApplyListChange);
		On<ShoppingItemRemoved>(ApplyListChange);
		On<ShoppingItemQuantityAdjusted>(ApplyListChange);
		On<ShoppingItemBought>(e => items.Apply(e));
		On<ShoppingItemConsumed>(e => items.Apply(e));
		On<ShoppingItemUndoBought>(e => items.Apply(e));
		On<ShoppingItemAddedAsAtHome>(e => items.Apply(e));
		On<ShoppingItemMarkedAsFrozen>(_ => { });
		On<ShoppingModeStarted>(OnShoppingModeStarted);
		On<ShoppingModeEnded>(_ => OnShoppingModeEnded());
	}

	public static ShoppingLedger Create(OwnerIdentifier ownerId)
	{
		return new ShoppingLedger
		{
			Identifier = ShoppingLedgerIdentifier.CreateNew(),
			OwnerId = ownerId,
		};
	}

	public static ShoppingLedger FromEvents(
		ShoppingLedgerIdentifier identifier,
		OwnerIdentifier ownerId,
		IEnumerable<IDomainEvent> events,
		AggregateVersion? startVersion = null)
	{
		var ledger = new ShoppingLedger { Identifier = identifier, OwnerId = ownerId };
		ledger.LoadFromHistory(events, startVersion);

		return ledger;
	}

	public ShoppingLedger AddItem(ItemName itemName, Quantity quantity, ItemSource source)
	{
		RaiseEvent(new ShoppingItemAdded(itemName, quantity, source));
		return this;
	}

	public ShoppingLedger MarkBought(ItemName itemName, Quantity quantity)
	{
		RaiseEvent(new ShoppingItemBought(itemName, quantity));
		return this;
	}

	public ShoppingLedger MarkConsumed(ItemName itemName, Quantity quantity, ItemSource source)
	{
		RaiseEvent(new ShoppingItemConsumed(itemName, quantity, source));
		return this;
	}

	public ShoppingLedger RemoveItem(ItemName itemName, Quantity quantity, RemovalReason? reason = null)
	{
		RaiseEvent(new ShoppingItemRemoved(itemName, quantity, reason));
		return this;
	}

	public ShoppingLedger AdjustQuantity(ItemName itemName, Quantity newQuantity)
	{
		RaiseEvent(new ShoppingItemQuantityAdjusted(itemName, newQuantity));
		return this;
	}

	public ShoppingLedger UndoBought(ItemName itemName, Quantity quantity)
	{
		// Refuse to raise the event if it would push Bought negative. The
		// item state still clamps for replay safety, but new
		// events should never violate the invariant in the first place — a
		// silent clamp made misuse invisible to callers.
		var currentBought = items.Find(itemName, quantity.Unit)?.Bought.Value ?? 0m;
		var rule = new UndoCannotExceedBoughtRule(currentBought, quantity.Amount.Value);
		if (rule.IsBroken()) throw new BusinessRuleValidationException(rule);

		RaiseEvent(new ShoppingItemUndoBought(itemName, quantity));
		return this;
	}

	// Takes back a purchase recorded by checking an item off, e.g. when the
	// user unchecks it again. Never takes back more than was bought, so an
	// item checked before purchases were tracked unchecks cleanly.
	public ShoppingLedger RevertPurchase(ItemName itemName, Quantity quantity)
	{
		var bought = items.Find(itemName, quantity.Unit)?.Bought.Value ?? 0m;
		if (bought <= 0) return this;

		var reverted = Quantity.Of(Amount.From(Math.Min(bought, quantity.Amount.Value)), quantity.Unit);
		RaiseEvent(new ShoppingItemUndoBought(itemName, reverted));
		return this;
	}

	// Ticking an item off the merged list buys whatever is still open of it;
	// an item that is already fully bought (or unknown) stays as it is.
	public ShoppingLedger MarkRemainingBought(ItemName itemName, Unit? unit)
	{
		if (items.Find(itemName, unit) is not { Remaining: > 0 } state) return this;

		return MarkBought(itemName, Quantity.Of(Amount.From(state.Remaining), unit));
	}

	// Unticking it again takes back what was bought for the current entry;
	// earlier purchases of the same item stay in the stock.
	public ShoppingLedger RevertListPurchases(ItemName itemName, Unit? unit)
	{
		if (items.Find(itemName, unit) is not { BoughtOfList.Value: > 0 } state) return this;

		return RevertPurchase(itemName, Quantity.Of(state.BoughtOfList, unit));
	}

	public ShoppingLedger AddAsAtHome(ItemName itemName, Quantity quantity)
	{
		RaiseEvent(new ShoppingItemAddedAsAtHome(itemName, quantity));
		return this;
	}

	public ShoppingLedger MarkAsFrozen(ItemName itemName, Unit? unit)
	{
		RaiseEvent(new ShoppingItemMarkedAsFrozen(itemName, unit));
		return this;
	}

	public ShoppingLedger StartShoppingMode()
	{
		if (IsInShoppingMode) return this;
		RaiseEvent(new ShoppingModeStarted(DateTime.UtcNow));
		return this;
	}

	public ShoppingLedger EndShoppingMode(bool acceptPendingChanges)
	{
		if (!IsInShoppingMode) return this;
		RaiseEvent(new ShoppingModeEnded(acceptPendingChanges));
		return this;
	}

	private void ApplyListChange(IDomainEvent domainEvent)
	{
		items.Apply(domainEvent);
		if (IsInShoppingMode)
		{
			PendingChangesCount++;
		}
	}

	private void OnShoppingModeStarted(ShoppingModeStarted e)
	{
		IsInShoppingMode = true;
		ShoppingModeStartedAt = e.SnapshotTakenAt;
		PendingChangesCount = 0;
	}

	private void OnShoppingModeEnded()
	{
		IsInShoppingMode = false;
		ShoppingModeStartedAt = null;
		PendingChangesCount = 0;
	}
}
