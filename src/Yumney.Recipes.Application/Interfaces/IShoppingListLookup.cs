namespace SmartSolutionsLab.Yumney.Recipes.Application.Interfaces;

/// <summary>
/// Consumer-defined contract for fetching the user's merged active shopping
/// list from the Shopping module. Owned by Recipes (the chat surface is the
/// consumer) per CLAUDE.md cross-module rule + ADR 0002.
/// </summary>
public interface IShoppingListLookup
{
	/// <summary>Get the merged shopping list across all active lists.</summary>
	/// <param name="includePastBought">Whether to include items already bought.</param>
	/// <param name="cancellationToken">Cancellation propagated to the call.</param>
	/// <returns>Consumer-flavored merged list, or null if the upstream call fails.</returns>
	Task<ShoppingListLookupResult?> GetMergedAsync(bool includePastBought = false, CancellationToken cancellationToken = default);
}
