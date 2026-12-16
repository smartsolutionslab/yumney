using SmartSolutionsLab.Yumney.Shopping.Application.Foods;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;

namespace SmartSolutionsLab.Yumney.Shopping.Application.Interfaces;

/// <summary>
/// Identifies item names the built-in catalogue does not know. Returns only
/// the names it could identify; an unavailable model yields an empty result
/// rather than an error.
/// </summary>
public interface IFoodInterpreter
{
	Task<IReadOnlyDictionary<ItemName, ResolvedFood>> InterpretAsync(
		IReadOnlyCollection<ItemName> names,
		CancellationToken cancellationToken = default);
}
