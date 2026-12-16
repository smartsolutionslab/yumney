using System.Buffers;

namespace SmartSolutionsLab.Yumney.Recipes.Extraction.Services;

#pragma warning disable SA1601
public static partial class IngredientLineParser
#pragma warning restore SA1601
{
	private static readonly SearchValues<char> VulgarFractionCharacters = SearchValues.Create("½¼¾⅓⅔⅛⅜⅝⅞");

	private static readonly Dictionary<char, decimal> VulgarFractions = new()
	{
		['½'] = 0.5m,
		['¼'] = 0.25m,
		['¾'] = 0.75m,
		['⅓'] = 0.33m,
		['⅔'] = 0.67m,
		['⅛'] = 0.125m,
		['⅜'] = 0.375m,
		['⅝'] = 0.625m,
		['⅞'] = 0.875m,
	};

	// Spellings seen in German and English recipes → one canonical unit, so "EL", "Esslöffel" and
	// "Essl." merge on the shopping list. Units stay in the recipe's language; only the spelling is unified.
	private static readonly Dictionary<string, string> UnitAliases = BuildUnitAliases(
		("g", ["g", "gr", "gramm", "gram", "grams"]),
		("kg", ["kg", "kilo", "kilogramm", "kilogram", "kilograms"]),
		("mg", ["mg", "milligramm", "milligram", "milligrams"]),
		("ml", ["ml", "milliliter", "millilitre", "milliliters", "millilitres"]),
		("cl", ["cl", "zentiliter", "centiliter"]),
		("dl", ["dl", "deziliter", "deciliter"]),
		("l", ["l", "ltr", "liter", "litre", "liters", "litres"]),
		("EL", ["el", "essl", "esslöffel", "eßlöffel"]),
		("TL", ["tl", "teel", "teelöffel"]),
		("tbsp", ["tbsp", "tbs", "tablespoon", "tablespoons"]),
		("tsp", ["tsp", "teaspoon", "teaspoons"]),
		("cup", ["cup", "cups"]),
		("oz", ["oz", "ounce", "ounces"]),
		("fl oz", ["fl oz", "fl. oz", "fluid ounce", "fluid ounces"]),
		("lb", ["lb", "lbs", "pound", "pounds"]),
		("Prise", ["prise", "prisen"]),
		("pinch", ["pinch", "pinches"]),
		("Msp.", ["msp", "messerspitze", "messerspitzen"]),
		("Stück", ["stück", "stk", "st"]),
		("piece", ["piece", "pieces", "pc", "pcs"]),
		("Zehe", ["zehe", "zehen"]),
		("clove", ["clove", "cloves"]),
		("Bund", ["bund", "bünde"]),
		("bunch", ["bunch", "bunches"]),
		("Dose", ["dose", "dosen"]),
		("can", ["can", "cans", "tin", "tins"]),
		("Packung", ["packung", "packungen", "pck", "pkg", "päckchen", "pack"]),
		("Becher", ["becher"]),
		("Glas", ["glas", "gläser"]),
		("Flasche", ["flasche", "flaschen"]),
		("Scheibe", ["scheibe", "scheiben"]),
		("slice", ["slice", "slices"]),
		("Tasse", ["tasse", "tassen"]),
		("Zweig", ["zweig", "zweige"]),
		("sprig", ["sprig", "sprigs"]),
		("Blatt", ["blatt", "blätter"]),
		("Würfel", ["würfel"]),
		("Handvoll", ["handvoll", "handful", "handfuls"]),
		("Spritzer", ["spritzer"]),
		("dash", ["dash", "dashes"]));

	private static string? CanonicalUnit(string spelling)
	{
		var key = spelling.Trim().TrimEnd('.').ToLowerInvariant();
		return UnitAliases.GetValueOrDefault(key);
	}

	private static Dictionary<string, string> BuildUnitAliases(params (string Canonical, string[] Spellings)[] units)
	{
		Dictionary<string, string> aliases = new(StringComparer.Ordinal);
		foreach (var (canonical, spellings) in units)
		{
			foreach (var spelling in spellings)
			{
				aliases[spelling] = canonical;
			}
		}

		return aliases;
	}
}
