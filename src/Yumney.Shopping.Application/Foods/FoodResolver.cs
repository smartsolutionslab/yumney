using SmartSolutionsLab.Yumney.Shared.Quantities.Foods;
using SmartSolutionsLab.Yumney.Shopping.Application.Interfaces;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;

namespace SmartSolutionsLab.Yumney.Shopping.Application.Foods;

/// <summary>
/// Catalogue first, then names the model identified earlier, then the model
/// itself. Whatever the model identifies is remembered, so a name is only
/// ever interpreted once and keeps its key.
/// </summary>
/// <param name="aliases">Names the model identified earlier.</param>
/// <param name="interpreter">Model-backed identification for names nobody knows yet.</param>
public sealed class FoodResolver(IFoodAliasRepository aliases, IFoodInterpreter interpreter) : IFoodResolver
{
	public async Task<ResolvedFood> ResolveAsync(ItemName name, CancellationToken cancellationToken = default)
	{
		var foods = await ResolveManyAsync([name], cancellationToken);
		return foods[name];
	}

	public async Task<IReadOnlyDictionary<ItemName, ResolvedFood>> ResolveManyAsync(
		IReadOnlyCollection<ItemName> names,
		CancellationToken cancellationToken = default)
	{
		var (foods, unknown) = SplitByCatalog(names);
		if (unknown.Count == 0) return foods;

		foreach (var (name, food) in await ResolveBeyondCatalogAsync(unknown, cancellationToken))
		{
			foods[name] = food;
		}

		return foods;
	}

	public async Task<IReadOnlyDictionary<ItemName, ResolvedFood>> ResolveKnownAsync(
		IReadOnlyCollection<ItemName> names,
		CancellationToken cancellationToken = default)
	{
		var (foods, unknown) = SplitByCatalog(names);
		if (unknown.Count == 0) return foods;

		var remembered = await aliases.FindManyAsync(unknown, cancellationToken);
		foreach (var name in unknown)
		{
			foods[name] = remembered.GetValueOrDefault(name) ?? ResolvedFood.Unknown(name);
		}

		return foods;
	}

	private static (Dictionary<ItemName, ResolvedFood> Foods, List<ItemName> Unknown) SplitByCatalog(IReadOnlyCollection<ItemName> names)
	{
		Dictionary<ItemName, ResolvedFood> foods = [];
		List<ItemName> unknown = [];
		foreach (var name in names.Distinct())
		{
			var catalogFood = FoodCatalog.Find(name.Value);
			if (catalogFood is null)
			{
				unknown.Add(name);
			}
			else
			{
				foods[name] = ResolvedFood.From(catalogFood);
			}
		}

		return (foods, unknown);
	}

	// The model may name a food the catalogue already has ("Rispentomaten" →
	// "tomato"); the catalogue's key, names and aisle then win.
	private static ResolvedFood AlignWithCatalog(ResolvedFood interpreted)
	{
		var catalogFood = FoodCatalog.Find(interpreted.Key.Value);
		return catalogFood is null ? interpreted : ResolvedFood.From(catalogFood);
	}

	private async Task<Dictionary<ItemName, ResolvedFood>> ResolveBeyondCatalogAsync(
		List<ItemName> names,
		CancellationToken cancellationToken)
	{
		Dictionary<ItemName, ResolvedFood> foods = new(await aliases.FindManyAsync(names, cancellationToken));

		List<ItemName> neverSeen = [.. names.Where(name => !foods.ContainsKey(name))];
		if (neverSeen.Count > 0)
		{
			var interpreted = await interpreter.InterpretAsync(neverSeen, cancellationToken);
			Dictionary<ItemName, ResolvedFood> learned = interpreted.ToDictionary(pair => pair.Key, pair => AlignWithCatalog(pair.Value));
			if (learned.Count > 0)
			{
				await aliases.RememberAsync(learned, cancellationToken);
			}

			foreach (var name in neverSeen)
			{
				foods[name] = learned.GetValueOrDefault(name) ?? ResolvedFood.Unknown(name);
			}
		}

		return foods;
	}
}
