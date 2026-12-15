namespace SmartSolutionsLab.Yumney.Shared.Quantities.Foods;

/// <summary>
/// Built-in bilingual catalogue of common foods. It resolves a name as
/// written on a recipe or shopping list ("Tomaten", "tomatoes") to one
/// <see cref="FoodKey"/> without a network call. Names it does not know are
/// left to the LLM-backed resolver in the Shopping module.
/// </summary>
public static partial class FoodCatalog
{
#pragma warning disable SA1311
	private static readonly IReadOnlyList<CatalogFood> foods = [.. Entries().Select(entry => entry.Food)];

	private static readonly Dictionary<string, CatalogFood> foodsByAlias = BuildIndex();
#pragma warning restore SA1311

	public static IReadOnlyList<CatalogFood> All => foods;

	public static CatalogFood? Find(string name)
	{
		if (string.IsNullOrWhiteSpace(name)) return null;

		var alias = Fold(FoodKey.NormalizeName(name));
		if (foodsByAlias.TryGetValue(alias, out var food)) return food;

		// Basic English plural: "lemons" is listed, "limes" resolves through "lime".
		if (alias.Length > 3 && alias.EndsWith('s') && !alias.EndsWith("ss", StringComparison.Ordinal))
		{
			return foodsByAlias.GetValueOrDefault(alias[..^1]);
		}

		return null;
	}

	// The catalogue key, or a key derived from the name itself when the food is unknown.
	public static FoodKey KeyFor(string name) => Find(name)?.Key ?? FoodKey.From(name);

	private static Dictionary<string, CatalogFood> BuildIndex()
	{
		Dictionary<string, CatalogFood> index = new(StringComparer.Ordinal);
		foreach (var (food, aliases) in Entries())
		{
			string[] names = [food.Key.Value, food.Names.German.Value, food.Names.English.Value, .. aliases];
			foreach (var name in names)
			{
				var alias = Fold(FoodKey.NormalizeName(name));
				if (index.TryGetValue(alias, out var existing) && existing != food)
				{
					throw new InvalidOperationException($"Food alias '{alias}' is listed for both '{existing.Key.Value}' and '{food.Key.Value}'.");
				}

				index[alias] = food;
			}
		}

		return index;
	}

	// "Möhre", "Moehre" and "Süßkartoffel", "Suesskartoffel" are the same word.
	private static string Fold(string name) => name
		.Replace("ä", "ae", StringComparison.Ordinal)
		.Replace("ö", "oe", StringComparison.Ordinal)
		.Replace("ü", "ue", StringComparison.Ordinal)
		.Replace("ß", "ss", StringComparison.Ordinal);

	private static IEnumerable<CatalogEntry> Entries() =>
	[
		.. Produce(),
		.. Dairy(),
		.. MeatAndFish(),
		.. Bakery(),
		.. Pantry(),
		.. Spices(),
		.. Beverages(),
		.. Frozen(),
		.. Household(),
	];

	private static CatalogEntry[] In(IngredientCategory category, params (string Key, string German, string English, string[] Aliases)[] rows) =>
		[.. rows.Select(row => new CatalogEntry(new CatalogFood(FoodKey.From(row.Key), FoodNames.Of(row.German, row.English), category), row.Aliases))];

	private sealed record CatalogEntry(CatalogFood Food, string[] Aliases);
}
