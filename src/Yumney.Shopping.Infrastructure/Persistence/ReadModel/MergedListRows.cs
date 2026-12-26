using System.Text.Json;
using SmartSolutionsLab.Yumney.Shared.Abstractions;
using SmartSolutionsLab.Yumney.Shared.Quantities;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger.Events;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;

namespace SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.ReadModel;

/// <summary>
/// Works out the merged shopping list from the ledger's history: one row per
/// food and unit that is on the list. The amounts come from
/// <see cref="LedgerItems"/>; this adds when things happened and where the
/// amounts came from.
/// </summary>
internal sealed class MergedListRows
{
	private readonly string ownerId;
	private readonly LedgerItems items = new();
	private readonly Dictionary<string, ShoppingLedgerReadItem> rows = [];
	private readonly Dictionary<string, List<SourceEntry>> sources = [];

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

	public static object KeyOf(ShoppingLedgerReadItem row) =>
		ShoppingItemState.KeyFor(ItemName.From(row.ItemName), Unit.FromNullable(row.Unit));

	private void Apply(IDomainEvent domainEvent)
	{
		if (items.Apply(domainEvent) is not var (before, after)) return;

		var key = after.GroupKey;
		var startsOver = before.IsBought && domainEvent is ShoppingItemAdded;
		if (!after.IsOnList || startsOver)
		{
			rows.Remove(key);
			sources.Remove(key);
		}

		if (!after.IsOnList) return;

		if (!rows.TryGetValue(key, out var row))
		{
			row = NewRow(after);
			rows[key] = row;
			sources[key] = [];
		}

		if (domainEvent is ShoppingItemAdded added)
		{
			sources[key].Add(new SourceEntry(added.Quantity.Amount, added.Source, added.OccurredOn));
		}

		Update(row, after, domainEvent.HappenedAt());
	}

#pragma warning disable SA1204
	private static void Update(ShoppingLedgerReadItem row, ShoppingItemState item, DateTime at)
	{
		row.TotalQuantity = item.OnList;
		row.BoughtAt = item.IsBought ? row.BoughtAt ?? at : null;
		row.IsBought = item.IsBought;
		row.LastUpdated = at;
	}
#pragma warning restore SA1204

	private ShoppingLedgerReadItem NewRow(ShoppingItemState item) => new()
	{
		Id = Guid.CreateVersion7(),
		OwnerId = ownerId,
		ItemName = item.ItemName,
		Unit = item.Unit?.Value,
		Category = (IngredientCategoryResolver.Resolve(item.ItemName) ?? IngredientCategory.Other).Value,
	};

	private sealed record SourceEntry(decimal Quantity, string Source, DateTime OccurredAt);
}
