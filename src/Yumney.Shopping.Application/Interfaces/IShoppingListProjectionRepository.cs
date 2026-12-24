using SmartSolutionsLab.Yumney.Shared.Paging;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;

namespace SmartSolutionsLab.Yumney.Shopping.Application.Interfaces;

/// <summary>
/// Overviews across shopping lists, read from the projection. It is updated shortly after a list
/// changes; a single list is read from <see cref="IShoppingListEventStore"/>, which is always current.
/// </summary>
public interface IShoppingListProjectionRepository
{
	Task<(IReadOnlyList<ShoppingListSummary> Items, ItemCount TotalCount)> GetByOwnerAsync(
		OwnerIdentifier owner,
		PagingOptions paging,
		SortingOptions<ShoppingListSortField> sorting,
		CancellationToken cancellationToken = default);

	Task<IReadOnlyList<ShoppingListIdentifier>> FindIdsByRecipeAsync(
		OwnerIdentifier owner,
		RecipeReference recipeReference,
		CancellationToken cancellationToken = default);
}
