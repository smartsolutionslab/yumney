using System.Globalization;
using System.Text.RegularExpressions;
using SmartSolutionsLab.Yumney.Recipes.Application.DTOs;

namespace SmartSolutionsLab.Yumney.Recipes.Extraction.Services;

/// <summary>
/// Splits a free-text ingredient line ("200 g Mehl", "1 ½ EL Öl", "2-3 cloves garlic") into amount,
/// unit and name. schema.org recipes only carry such lines, so without this every imported ingredient
/// kept its quantity inside the name, and neither servings scaling nor the shopping list could use it.
/// A line that does not start with a quantity ("Salz und Pfeffer") is kept whole as the name.
/// </summary>
#pragma warning disable SA1601
public static partial class IngredientLineParser
#pragma warning restore SA1601
{
	/// <summary>Parse one ingredient line.</summary>
	/// <param name="line">The raw line, e.g. "200 g Mehl".</param>
	/// <returns>The ingredient with amount and unit split off, or the whole line as name when it has no leading quantity.</returns>
	public static ExtractedIngredientDto Parse(string line)
	{
		var text = line.Trim();
		var match = LeadingQuantityPattern().Match(text);
		if (!match.Success || MultiplierPattern().IsMatch(match.Groups["rest"].Value)) return new ExtractedIngredientDto(text, null, null);

		// A range ("2-3 Zehen") is bought by its upper bound: better one clove too many than one too few.
		var amount = ParseQuantity(match.Groups[match.Groups["upper"].Success ? "upper" : "amount"].Value);
		if (amount is null) return new ExtractedIngredientDto(text, null, null);

		var (unit, rest) = SplitUnit(match.Groups["rest"].Value.Trim());
		var name = CleanName(rest);
		return name.Length == 0 ? new ExtractedIngredientDto(text, null, null) : new ExtractedIngredientDto(name, amount, unit);
	}

	/// <summary>
	/// Tidy an ingredient that already came structured (LLM output): unify the unit spelling and,
	/// when the model left amount and unit empty but kept them in the name, split them off.
	/// </summary>
	/// <param name="ingredient">The ingredient as extracted.</param>
	/// <returns>The same ingredient with a canonical unit, or the parsed name when amount and unit were missing.</returns>
	public static ExtractedIngredientDto Normalize(ExtractedIngredientDto ingredient)
	{
		var (name, amount, unit) = ingredient;
		if (amount is null && string.IsNullOrWhiteSpace(unit)) return Parse(name);

		return ingredient with { Unit = NormalizeUnit(unit) };
	}

	/// <summary>Map a unit spelling to the stored unit key ("Esslöffel" → "tbsp", "Gramm" → "g"); unknown units are kept trimmed.</summary>
	/// <param name="unit">The unit as written.</param>
	/// <returns>The canonical unit, the trimmed input when it is unknown, or null when empty.</returns>
	public static string? NormalizeUnit(string? unit)
	{
		if (string.IsNullOrWhiteSpace(unit)) return null;

		var trimmed = unit.Trim();
		return CanonicalUnit(trimmed) ?? trimmed;
	}

	private static (string? Unit, string Remainder) SplitUnit(string rest)
	{
		var words = rest.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
		if (words.Length >= 2 && CanonicalUnit($"{words[0]} {words[1]}") is { } twoWordUnit)
		{
			return (twoWordUnit, words.Length == 3 ? words[2] : string.Empty);
		}

		if (words.Length >= 1 && CanonicalUnit(words[0]) is { } unit)
		{
			return (unit, rest[words[0].Length..]);
		}

		return (null, rest);
	}

	private static string CleanName(string rest)
	{
		var name = rest.Trim().TrimStart(',', ':').Trim();
		if (name.StartsWith("of ", StringComparison.OrdinalIgnoreCase)) name = name[3..].Trim();

		// "(400 g) Tomaten" reads better as "Tomaten (400 g)".
		var leadingNote = LeadingParenthesisPattern().Match(name);
		return leadingNote.Success ? $"{leadingNote.Groups["name"].Value.Trim()} {leadingNote.Groups["note"].Value}" : name;
	}

	private static decimal? ParseQuantity(string raw)
	{
		var text = raw.Trim().Replace(',', '.');
		var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
		if (parts.Length == 2) return ParseQuantity(parts[0]) + ParseQuantity(parts[1]);

		var vulgar = text.IndexOfAny(VulgarFractionCharacters);
		if (vulgar > 0) return ParseQuantity(text[..vulgar]) + ParseQuantity(text[vulgar..]);
		if (vulgar == 0) return VulgarFractions[text[0]];

		var slash = text.IndexOf('/', StringComparison.Ordinal);
		if (slash > 0)
		{
			var numerator = ParseNumber(text[..slash]);
			var denominator = ParseNumber(text[(slash + 1)..]);
			return denominator is null or 0 ? null : Math.Round(numerator!.Value / denominator.Value, 2);
		}

		return ParseNumber(text);
	}

	private static decimal? ParseNumber(string text) =>
		decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) ? value : null;

	[GeneratedRegex(
		@"^(?<amount>\d+\s+\d+/\d+|\d+\s*[½¼¾⅓⅔⅛⅜⅝⅞]|\d+/\d+|\d+(?:[.,]\d+)?|[½¼¾⅓⅔⅛⅜⅝⅞])"
		+ @"(?:\s*(?:-|–|—|bis|to)\s*(?<upper>\d+\s*[½¼¾⅓⅔⅛⅜⅝⅞]|\d+/\d+|\d+(?:[.,]\d+)?|[½¼¾⅓⅔⅛⅜⅝⅞]))?"
		+ @"\s*(?<rest>[^\d\s].*)$")]
	private static partial Regex LeadingQuantityPattern();

	// "2 x 200 g Hack" is a pack count times a size; splitting it would buy two grams.
	[GeneratedRegex(@"^[x×]\s*\d", RegexOptions.IgnoreCase)]
	private static partial Regex MultiplierPattern();

	[GeneratedRegex(@"^(?<note>\([^)]*\))\s*(?<name>.+)$")]
	private static partial Regex LeadingParenthesisPattern();
}
