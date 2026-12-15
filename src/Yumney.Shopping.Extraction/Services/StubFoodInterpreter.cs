using SmartSolutionsLab.Yumney.Shopping.Application.Foods;
using SmartSolutionsLab.Yumney.Shopping.Application.Interfaces;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;

namespace SmartSolutionsLab.Yumney.Shopping.Extraction.Services;

/// <summary>
/// Identifies nothing, so automated runs need no LLM: foods the built-in
/// catalogue knows still resolve, every other name keeps a key of its own.
/// </summary>
public sealed class StubFoodInterpreter : IFoodInterpreter
{
	public Task<IReadOnlyDictionary<ItemName, ResolvedFood>> InterpretAsync(
		IReadOnlyCollection<ItemName> names,
		CancellationToken cancellationToken = default)
	{
		IReadOnlyDictionary<ItemName, ResolvedFood> nothing = new Dictionary<ItemName, ResolvedFood>();
		return Task.FromResult(nothing);
	}
}
