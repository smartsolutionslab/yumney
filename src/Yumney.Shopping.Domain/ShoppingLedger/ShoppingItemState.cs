using SmartSolutionsLab.Yumney.Shared.Abstractions;
using SmartSolutionsLab.Yumney.Shared.Quantities.Foods;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;

namespace SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger;

/// <summary>
/// One food in one unit: its current entry on the shopping list
/// (<see cref="OnList"/>, <see cref="BoughtOfList"/>) and, independent of the
/// list, everything ever bought and used up (<see cref="AtHome"/>).
/// </summary>
public sealed record ShoppingItemState : IEntity
{
	public ItemName ItemName { get; init; } = default!;

	public Unit? Unit { get; init; }

	public Amount OnList { get; init; } = Amount.From(0);

	public Amount BoughtOfList { get; init; } = Amount.From(0);

	public Amount Bought { get; init; } = Amount.From(0);

	public Amount Consumed { get; init; } = Amount.From(0);

	public Amount Removed { get; init; } = Amount.From(0);

	public Amount AtHome => Amount.From(Math.Max(0, Bought.Value - Consumed.Value - Removed.Value));

	public decimal Remaining => OnList.Value - BoughtOfList.Value;

	public bool IsOnList => OnList.Value > 0;

	public bool IsBought => IsOnList && Remaining <= 0;

	public string GroupKey => KeyFor(ItemName, Unit);

	// Keyed by food, so "Tomaten" bought and "tomatoes" undone are the same stock.
	public static string KeyFor(ItemName itemName, Unit? unit) =>
		$"{FoodCatalog.KeyFor(itemName.Value).Value}|{unit?.Value ?? string.Empty}";

	// An entry that is already bought is done: adding the item again starts a new one.
	internal ShoppingItemState PutOnList(ItemName itemName, Amount amount) =>
		IsOnList && !IsBought
			? this with { OnList = Amount.From(OnList + amount) }
			: this with { ItemName = itemName, OnList = amount, BoughtOfList = Amount.From(0) };

	internal ShoppingItemState Adjusted(Amount amount) => this with { OnList = amount };

	internal ShoppingItemState Purchased(Amount amount) => this with
	{
		Bought = Amount.From(Bought + amount),
		BoughtOfList = IsOnList ? Amount.From(BoughtOfList + amount) : BoughtOfList,
	};

	internal ShoppingItemState Stocked(Amount amount) => this with { Bought = Amount.From(Bought + amount) };

	internal ShoppingItemState PurchaseReverted(Amount amount) => this with
	{
		Bought = Minus(Bought, amount),
		BoughtOfList = Minus(BoughtOfList, amount),
	};

	internal ShoppingItemState UsedUp(Amount amount) => this with { Consumed = Amount.From(Consumed + amount) };

	// What is still open was never at home, so taking it off the list leaves the stock alone.
	internal ShoppingItemState TakenOff(Amount amount)
	{
		var open = Amount.From(Math.Max(0, Remaining));
		var onList = Minus(OnList, amount);
		return this with
		{
			OnList = onList,
			BoughtOfList = Amount.From(Math.Min(BoughtOfList, onList)),
			Removed = Amount.From(Removed + Minus(amount, open)),
		};
	}

	private static Amount Minus(Amount amount, Amount less) => Amount.From(Math.Max(0, amount - less));
}
