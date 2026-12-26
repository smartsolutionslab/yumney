using System.Text.Json;
using SmartSolutionsLab.Yumney.Shared.Abstractions;
using SmartSolutionsLab.Yumney.Shared.Quantities;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger.Events;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;

namespace SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.ReadModel;

/// <summary>
/// Works out the merged shopping list from the ledger's history: one row per
/// item name and unit that was put on the list and not taken off again.
/// Buying or cooking something that was never on the list adds no row.
/// </summary>
internal sealed class MergedListRows
{
	private readonly string ownerId;
	private readonly Dictionary<object, ShoppingLedgerReadItem> rows = [];
	private readonly Dictionary<object, List<SourceEntry>> sources = [];

	private MergedListRows(string ownerId) => this.ownerId = ownerId;

	public static IReadOnlyList<ShoppingLedgerReadItem> From(string ownerId, IEnumerable<IDomainEvent> history)
	{
		MergedListRows list = new(ownerId);
		foreach (var domainEvent in history)
		{
			list.Apply(domainEvent);
		}

		foreach (var (key, row) in list.rows)
		{
			row.SourcesJson = JsonSerializer.Serialize(list.sources[key]);
		}

		return [.. list.rows.Values];
	}

	public static object KeyOf(ShoppingLedgerReadItem row) => KeyOf(row.ItemName, row.Unit);

	private static object KeyOf(string itemName, string? unit) => (itemName.ToLowerInvariant(), unit);

	private void Apply(IDomainEvent domainEvent)
	{
		var at = domainEvent.HappenedAt();
		switch (domainEvent)
		{
			case ShoppingItemAdded added:
				Add(added, at);
				break;
			case ShoppingItemQuantityAdjusted adjusted:
				GetOrCreate(adjusted.ItemName, adjusted.NewQuantity.Unit, at).TotalQuantity = adjusted.NewQuantity.Amount;
				break;
			case ShoppingItemBought bought:
				SetBought(bought.ItemName, bought.Quantity.Unit, at, isBought: true);
				break;
			case ShoppingItemUndoBought undone:
				SetBought(undone.ItemName, undone.Quantity.Unit, at, isBought: false);
				break;
			case ShoppingItemRemoved removed:
				Remove(removed, at);
				break;
		}
	}

	private void Add(ShoppingItemAdded added, DateTime at)
	{
		var unit = added.Quantity.Unit;
		GetOrCreate(added.ItemName, unit, at).TotalQuantity += added.Quantity.Amount;
		sources[KeyOf(added.ItemName, unit?.Value)].Add(new SourceEntry(added.Quantity.Amount, added.Source, added.OccurredOn));
	}

	// The row only knows "bought or not", not how much: any taken-back purchase
	// reopens the item, so the merged list shows it as still to buy.
	private void SetBought(ItemName itemName, Unit? unit, DateTime at, bool isBought)
	{
		if (!rows.TryGetValue(KeyOf(itemName, unit?.Value), out var row)) return;

		row.IsBought = isBought;
		row.BoughtAt = isBought ? at : null;
		row.LastUpdated = at;
	}

	private void Remove(ShoppingItemRemoved removed, DateTime at)
	{
		var key = KeyOf(removed.ItemName, removed.Quantity.Unit?.Value);
		if (!rows.TryGetValue(key, out var row)) return;

		row.TotalQuantity -= removed.Quantity.Amount;
		row.LastUpdated = at;
		if (row.TotalQuantity > 0) return;

		rows.Remove(key);
		sources.Remove(key);
	}

	private ShoppingLedgerReadItem GetOrCreate(ItemName itemName, Unit? unit, DateTime at)
	{
		var key = KeyOf(itemName, unit?.Value);
		if (!rows.TryGetValue(key, out var row))
		{
			row = new ShoppingLedgerReadItem
			{
				Id = Guid.CreateVersion7(),
				OwnerId = ownerId,
				ItemName = itemName,
				Unit = unit?.Value,
				Category = (IngredientCategoryResolver.Resolve(itemName) ?? IngredientCategory.Other).Value,
			};
			rows[key] = row;
			sources[key] = [];
		}

		row.LastUpdated = at;
		return row;
	}

	private sealed record SourceEntry(decimal Quantity, string Source, DateTime OccurredAt);
}
