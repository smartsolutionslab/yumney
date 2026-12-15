using SmartSolutionsLab.Yumney.Shared.Quantities;

namespace SmartSolutionsLab.Yumney.Shopping.Client;

public interface IShoppingClient
{
	Task<ShoppingBalanceResponse?> GetBalanceAsync(CancellationToken cancellationToken = default);

	Task AddItemAsync(AddShoppingItemRequest request, CancellationToken cancellationToken = default);

	/// <summary>Fetch the user's merged active shopping list. GET /api/v1/shopping-lists/merged.</summary>
	/// <param name="includePastBought">Whether to include items that have been bought.</param>
	/// <param name="cancellationToken">Cancellation propagated to the HTTP call.</param>
	/// <returns>The merged list, or null if the upstream call fails / returns 404.</returns>
	Task<MergedShoppingListResponse?> GetMergedListAsync(bool includePastBought = false, CancellationToken cancellationToken = default);

	/// <summary>Create a shopping list from one or more recipes. POST /api/v1/shopping-lists/from-recipes.</summary>
	/// <param name="body">Title plus the list of recipes to include.</param>
	/// <param name="cancellationToken">Cancellation propagated to the HTTP call.</param>
	/// <returns>True on 2xx, false on any error.</returns>
	Task<bool> CreateListFromRecipesAsync(CreateListFromRecipesBody body, CancellationToken cancellationToken = default);

	/// <summary>Remove an item from the user's active shopping list. DELETE /api/v1/shopping-lists/items.</summary>
	/// <param name="body">Item name + optional quantity / reason.</param>
	/// <param name="cancellationToken">Cancellation propagated to the HTTP call.</param>
	/// <returns>True on 2xx, false on any error.</returns>
	Task<bool> RemoveItemAsync(RemoveShoppingItemBody body, CancellationToken cancellationToken = default);
}
