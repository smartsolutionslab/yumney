using SmartSolutionsLab.Yumney.Shopping.Application.Foods;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;

namespace SmartSolutionsLab.Yumney.Shopping.Application.Interfaces;

/// <summary>
/// Resolves item names to language-independent foods, so "Tomaten" and
/// "tomatoes" count as the same stock. Never fails: an item nobody can
/// identify resolves to a key derived from its own name.
/// </summary>
public interface IFoodResolver
{
	Task<ResolvedFood> ResolveAsync(ItemName name, CancellationToken cancellationToken = default);

	Task<IReadOnlyDictionary<ItemName, ResolvedFood>> ResolveManyAsync(
		IReadOnlyCollection<ItemName> names,
		CancellationToken cancellationToken = default);
}
