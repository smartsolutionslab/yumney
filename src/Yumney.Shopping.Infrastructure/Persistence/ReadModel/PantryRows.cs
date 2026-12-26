using SmartSolutionsLab.Yumney.Shared.Abstractions;
using SmartSolutionsLab.Yumney.Shared.Quantities;
using SmartSolutionsLab.Yumney.Shopping.Application.Foods;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger.Events;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;

namespace SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.ReadModel;

/// <summary>
/// Works out what is at home from the ledger's history. Rows are keyed by food,
/// not by the name as written: "Tomaten" bought and "tomatoes" cooked land on
/// the same row, which keeps the first name it saw.
/// </summary>
internal sealed class PantryRows
{
	private readonly string ownerId;
	private readonly IReadOnlyDictionary<ItemName, ResolvedFood> foods;
	private readonly LedgerItems items = new();
	private readonly Dictionary<object, IngredientBalanceReadItem> rows = [];

	private PantryRows(string ownerId, IReadOnlyDictionary<ItemName, ResolvedFood> foods)
	{
		this.ownerId = ownerId;
		this.foods = foods;
	}

	/// <summary>Replays the history.</summary>
	/// <param name="ownerId">Whose pantry it is.</param>
	/// <param name="history">The ledger's events in order.</param>
	/// <param name="foods">The food behind every name from <see cref="NamesIn"/>.</param>
	/// <returns>One row per food and unit.</returns>
	public static IReadOnlyList<IngredientBalanceReadItem> From(
		string ownerId,
		IEnumerable<IDomainEvent> history,
		IReadOnlyDictionary<ItemName, ResolvedFood> foods)
	{
		PantryRows pantry = new(ownerId, foods);
		foreach (var domainEvent in history)
		{
			pantry.Apply(domainEvent);
		}

		return [.. pantry.rows.Values];
	}

	public static IReadOnlyCollection<ItemName> NamesIn(IEnumerable<IDomainEvent> history) =>
		[.. history.Select(NameIn).OfType<ItemName>().Distinct()];

	public static object KeyOf(IngredientBalanceReadItem row) => (row.NameKey, row.Unit);

	private static ItemName? NameIn(IDomainEvent domainEvent) => domainEvent switch
	{
		ShoppingItemBought bought => bought.ItemName,
		ShoppingItemAddedAsAtHome atHome => atHome.ItemName,
		ShoppingItemConsumed consumed => consumed.ItemName,
		ShoppingItemRemoved removed => removed.ItemName,
		ShoppingItemUndoBought undone => undone.ItemName,
		ShoppingItemMarkedAsFrozen frozen => frozen.ItemName,
		_ => null,
	};

	// Taking something off the list that was still to buy does not touch the stock.
	private static decimal TakenFromStock(ItemChange? change) => change is null ? 0 : change.After.Removed - change.Before.Removed;

	private void Apply(IDomainEvent domainEvent)
	{
		var at = domainEvent.HappenedAt();
		var change = items.Apply(domainEvent);
		switch (domainEvent)
		{
			case ShoppingItemBought bought:
				Stock(bought.ItemName, bought.Quantity, at);
				break;
			case ShoppingItemAddedAsAtHome atHome:
				Stock(atHome.ItemName, atHome.Quantity, at);
				break;
			case ShoppingItemConsumed consumed:
				GetOrCreate(consumed.ItemName, consumed.Quantity.Unit, at).ConsumedTotal += consumed.Quantity.Amount;
				break;
			case ShoppingItemRemoved removed when TakenFromStock(change) is > 0 and var amount:
				GetOrCreate(removed.ItemName, removed.Quantity.Unit, at).RemovedTotal += amount;
				break;
			case ShoppingItemUndoBought undone:
				var row = GetOrCreate(undone.ItemName, undone.Quantity.Unit, at);
				row.BoughtTotal = Math.Max(0, row.BoughtTotal - undone.Quantity.Amount);
				break;
			case ShoppingItemMarkedAsFrozen frozen:
				Freeze(frozen, at);
				break;
		}
	}

	private void Stock(ItemName itemName, Quantity quantity, DateTime at)
	{
		var row = GetOrCreate(itemName, quantity.Unit, at);
		row.BoughtTotal += quantity.Amount;
		row.LastBoughtAt = at;
	}

	// Freezing something that isn't on the ledger is a no-op rather than a phantom entry.
	private void Freeze(ShoppingItemMarkedAsFrozen frozen, DateTime at)
	{
		if (!rows.TryGetValue((foods[frozen.ItemName].Key.Value, frozen.Unit?.Value), out var row)) return;

		row.Category = IngredientCategory.Frozen.Value;
		row.LastBoughtAt = at;
		row.LastUpdated = at;
	}

	private IngredientBalanceReadItem GetOrCreate(ItemName itemName, Unit? unit, DateTime at)
	{
		var food = foods[itemName];
		var key = (food.Key.Value, unit?.Value);
		if (!rows.TryGetValue(key, out var row))
		{
			row = new IngredientBalanceReadItem
			{
				Id = Guid.CreateVersion7(),
				OwnerId = ownerId,
				ItemName = itemName,
				NameKey = food.Key.Value,
				Unit = unit?.Value,
				Category = (food.Category ?? IngredientCategoryResolver.Resolve(itemName) ?? IngredientCategory.Other).Value,
			};
			rows[key] = row;
		}

		row.LastUpdated = at;
		return row;
	}
}
