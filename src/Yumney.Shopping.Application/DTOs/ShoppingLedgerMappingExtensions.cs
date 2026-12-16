using SmartSolutionsLab.Yumney.Shared.Quantities;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;

namespace SmartSolutionsLab.Yumney.Shopping.Application.DTOs;

public static class ShoppingLedgerMappingExtensions
{
	public static ShoppingModeDto InactiveShoppingMode { get; } = new(IsActive: false, StartedAt: null, PendingChangesCount: 0);

	public static ShoppingModeDto ToShoppingModeDto(this ShoppingLedger ledger) =>
		new(ledger.IsInShoppingMode, ledger.ShoppingModeStartedAt, ledger.PendingChangesCount);

	public static AddedItemDto ToAddedItemDto(
		this ShoppingLedger ledger,
		ItemName itemName,
		Quantity quantity,
		IngredientCategory category,
		ItemSource source) =>
		new(
			itemName.Value,
			quantity.Amount,
			quantity.Unit?.Value,
			category.Value,
			source.Value,
			ledger.Identifier);
}
