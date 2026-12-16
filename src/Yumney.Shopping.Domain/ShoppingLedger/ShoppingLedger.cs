using System.Collections.ObjectModel;
using SmartSolutionsLab.Yumney.Shared.Abstractions;
using SmartSolutionsLab.Yumney.Shared.Quantities.Foods;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger.Events;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger.Rules;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;

namespace SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger;

public sealed class ShoppingLedger : EventSourcedAggregate<ShoppingLedgerIdentifier>
{
	private readonly Dictionary<string, ShoppingItemState> items = new(StringComparer.OrdinalIgnoreCase);

	public OwnerIdentifier OwnerId { get; private set; } = default!;

	// ReadOnlyDictionary wraps the live store so callers can read but can't
	// downcast to Dictionary<,> and mutate state behind the aggregate's back.
	// ShoppingItemState is itself an immutable record, so a snapshot copy
	// would be redundant — the wrapper alone is enough.
	public IReadOnlyDictionary<string, ShoppingItemState> Items => new ReadOnlyDictionary<string, ShoppingItemState>(items);

	public bool IsInShoppingMode { get; private set; }

	public DateTime? ShoppingModeStartedAt { get; private set; }

	public int PendingChangesCount { get; private set; }

	private ShoppingLedger()
	{
		On<ShoppingItemAdded>(OnItemAdded);
		On<ShoppingItemBought>(OnItemBought);
		On<ShoppingItemConsumed>(OnItemConsumed);
		On<ShoppingItemRemoved>(OnItemRemoved);
		On<ShoppingItemQuantityAdjusted>(OnQuantityAdjusted);
		On<ShoppingItemUndoBought>(OnUndoBought);
		On<ShoppingItemAddedAsAtHome>(OnAddedAsAtHome);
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
		// OnUndoBought apply handler still clamps for replay safety, but new
		// events should never violate the invariant in the first place — a
		// silent clamp made misuse invisible to callers.
		var key = KeyFor(itemName, quantity.Unit);
		var currentBought = items.TryGetValue(key, out var current) ? current.Bought.Value : 0m;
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
		var bought = items.TryGetValue(KeyFor(itemName, quantity.Unit), out var current) ? current.Bought.Value : 0m;
		if (bought <= 0) return this;

		var reverted = Quantity.Of(Amount.From(Math.Min(bought, quantity.Amount.Value)), quantity.Unit);
		RaiseEvent(new ShoppingItemUndoBought(itemName, reverted));
		return this;
	}

	// Ticking an item off the merged list buys whatever is still open of it;
	// an item that is already fully bought (or unknown) stays as it is.
	public ShoppingLedger MarkRemainingBought(ItemName itemName, Unit? unit)
	{
		if (!items.TryGetValue(KeyFor(itemName, unit), out var state) || state.Remaining <= 0) return this;

		return MarkBought(itemName, Quantity.Of(Amount.From(state.Remaining), unit));
	}

	// Unticking it again takes back everything bought of that item.
	public ShoppingLedger RevertAllPurchases(ItemName itemName, Unit? unit)
	{
		if (!items.TryGetValue(KeyFor(itemName, unit), out var state) || state.Bought.Value <= 0) return this;

		return RevertPurchase(itemName, Quantity.Of(state.Bought, unit));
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

	private void OnItemAdded(ShoppingItemAdded e)
	{
		UpdateItem(e.ItemName, e.Quantity.Unit, s => s with { OnList = Amount.From(s.OnList + e.Quantity.Amount) });
		if (IsInShoppingMode)
		{
			PendingChangesCount++;
		}
	}

	private void OnItemBought(ShoppingItemBought e) =>
		UpdateItem(e.ItemName, e.Quantity.Unit, s => s with { Bought = Amount.From(s.Bought + e.Quantity.Amount) });

	private void OnItemConsumed(ShoppingItemConsumed e) =>
		UpdateItem(e.ItemName, e.Quantity.Unit, s => s with { Consumed = Amount.From(s.Consumed + e.Quantity.Amount) });

	private void OnItemRemoved(ShoppingItemRemoved e)
	{
		UpdateItem(e.ItemName, e.Quantity.Unit, s => s with { Removed = Amount.From(s.Removed + e.Quantity.Amount) });
		if (IsInShoppingMode)
		{
			PendingChangesCount++;
		}
	}

	private void OnQuantityAdjusted(ShoppingItemQuantityAdjusted e)
	{
		UpdateItem(e.ItemName, e.NewQuantity.Unit, s => s with { OnList = e.NewQuantity.Amount });
		if (IsInShoppingMode)
		{
			PendingChangesCount++;
		}
	}

	private void OnUndoBought(ShoppingItemUndoBought e) =>
		UpdateItem(e.ItemName, e.Quantity.Unit, s => s with { Bought = Amount.From(Math.Max(0, s.Bought - e.Quantity.Amount)) });

	private void OnAddedAsAtHome(ShoppingItemAddedAsAtHome e) =>
		UpdateItem(e.ItemName, e.Quantity.Unit, s => s with { Bought = Amount.From(s.Bought + e.Quantity.Amount) });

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

#pragma warning disable SA1204
	// Keyed by food, so "Tomaten" bought and "tomatoes" undone are the same stock.
	private static string KeyFor(ItemName itemName, Unit? unit) =>
		$"{FoodCatalog.KeyFor(itemName.Value).Value}|{unit?.Value ?? string.Empty}";

	private void UpdateItem(ItemName itemName, Unit? unit, Func<ShoppingItemState, ShoppingItemState> update)
	{
		var key = KeyFor(itemName, unit);
		if (!items.TryGetValue(key, out var current))
		{
			current = new ShoppingItemState { ItemName = itemName, Unit = unit };
		}

		items[key] = update(current);
	}
}
