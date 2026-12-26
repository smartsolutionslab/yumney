using SmartSolutionsLab.Yumney.Shared.Persistence;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;

namespace SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.ReadModel;

/// <summary>Copies a list's current state into read-model rows; the projection sets the timestamps.</summary>
internal static class ShoppingListRowMappingExtensions
{
	public static ShoppingListSummaryReadItem ToSummaryRow(this ShoppingList list) => new()
	{
		Id = list.Identifier.Value,
		OwnerId = list.Owner.Value,
		Title = list.Title.Value,
		RecipeIdentifier = list.RecipeReference?.Value,
		ItemCount = list.Items.Count,
		CreatedAt = list.CreatedAt.ToStoredPrecision(),
	};

	public static IReadOnlyList<ShoppingListItemReadItem> ToItemRows(this ShoppingList list) =>
		[.. list.Items.Select(item => item.ToRow(list))];

	private static ShoppingListItemReadItem ToRow(this ShoppingListItem item, ShoppingList list) => new()
	{
		Id = item.Id.Value,
		ListId = list.Identifier.Value,
		OwnerId = list.Owner.Value,
		Name = item.Name.Value,
		QuantityAmount = item.Quantity?.Amount.Value,
		QuantityUnit = item.Quantity?.Unit?.Value,
		Category = item.Category.Value,
		IsChecked = item.IsChecked,
		CreatedAt = list.CreatedAt,
	};
}
