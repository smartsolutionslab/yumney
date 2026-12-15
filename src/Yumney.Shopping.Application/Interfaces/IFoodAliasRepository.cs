using SmartSolutionsLab.Yumney.Shopping.Application.Foods;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;

namespace SmartSolutionsLab.Yumney.Shopping.Application.Interfaces;

/// <summary>
/// Remembers which food a name stands for once the model has identified it,
/// so every later lookup of that name gets the same answer without a model call.
/// </summary>
public interface IFoodAliasRepository
{
	Task<IReadOnlyDictionary<ItemName, ResolvedFood>> FindManyAsync(
		IReadOnlyCollection<ItemName> names,
		CancellationToken cancellationToken = default);

	Task RememberAsync(
		IReadOnlyDictionary<ItemName, ResolvedFood> foods,
		CancellationToken cancellationToken = default);
}
