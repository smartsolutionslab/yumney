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

	// Spellings seen in German and English recipes → the unit keys the app stores and translates for display
	// (KNOWN_UNITS in the client: "tbsp" shows as "EL" in German). Units without such a key keep a single spelling.
	private static readonly Dictionary<string, string> UnitAliases = BuildUnitAliases(
		("g", ["g", "gr", "gramm", "gram", "grams"]),
		("kg", ["kg", "kilo", "kilogramm", "kilogram", "kilograms"]),
		("mg", ["mg", "milligramm", "milligram", "milligrams"]),
		("ml", ["ml", "milliliter", "millilitre", "milliliters", "millilitres"]),
		("cl", ["cl", "zentiliter", "centiliter"]),
		("dl", ["dl", "deziliter", "deciliter"]),
		("l", ["l", "ltr", "liter", "litre", "liters", "litres"]),
		("tbsp", ["el", "essl", "esslöffel", "eßlöffel", "tbsp", "tbs", "tablespoon", "tablespoons"]),
		("tsp", ["tl", "teel", "teelöffel", "tsp", "teaspoon", "teaspoons"]),
		("cup", ["tasse", "tassen", "cup", "cups"]),
		("oz", ["oz", "ounce", "ounces"]),
		("fl oz", ["fl oz", "fl. oz", "fluid ounce", "fluid ounces"]),
		("lb", ["lb", "lbs", "pound", "pounds"]),
		("pinch", ["prise", "prisen", "pinch", "pinches"]),
		("piece", ["stück", "stk", "st", "piece", "pieces", "pc", "pcs"]),
		("clove", ["zehe", "zehen", "clove", "cloves"]),
		("bunch", ["bund", "bünde", "bunch", "bunches"]),
		("can", ["dose", "dosen", "can", "cans", "tin", "tins"]),
		("pack", ["packung", "packungen", "pck", "pkg", "päckchen", "pack", "packs"]),
		("slice", ["scheibe", "scheiben", "slice", "slices"]),
		("sprig", ["zweig", "zweige", "sprig", "sprigs"]),
		("sheet", ["blatt", "blätter", "sheet", "sheets"]),
		("stalk", ["stange", "stangen", "stalk", "stalks"]),
		("drop", ["tropfen", "drop", "drops"]),
		("handful", ["handvoll", "handful", "handfuls"]),
		("dash", ["spritzer", "dash", "dashes"]),
		("Msp.", ["msp", "messerspitze", "messerspitzen"]),
		("Becher", ["becher"]),
		("Glas", ["glas", "gläser"]),
		("Flasche", ["flasche", "flaschen"]),
		("Würfel", ["würfel"]));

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
