using System.Text.RegularExpressions;
using SmartSolutionsLab.Yumney.Shared.Abstractions;
using SmartSolutionsLab.Yumney.Shared.Guards;

namespace SmartSolutionsLab.Yumney.Shared.Quantities.Foods;

/// <summary>
/// Language-independent identity of a food: "Tomaten", "tomatoes" and
/// "Tomate" all share the key <c>tomato</c>. Stock and staples are matched
/// on this key instead of on the name as written.
/// </summary>
public sealed partial record FoodKey : IValueObject<string>
{
	public const int MaxLength = 200;

	public string Value { get; }

	private FoodKey(string value)
	{
		Value = Ensure.That(value).IsNotNullOrWhiteSpace().HasMaxLength(MaxLength).AndReturn();
	}

	public static FoodKey From(string value) => new(NormalizeName(value));

	// Lower-cases, trims and collapses inner whitespace, so the same name
	// written twice yields the same key even when no catalogue knows it.
	public static string NormalizeName(string name)
	{
		string validated = Ensure.That(name).IsNotNullOrWhiteSpace().AndReturn();
		return Whitespace().Replace(validated.Trim().ToLowerInvariant(), " ");
	}

	public static implicit operator string(FoodKey obj) => obj.Value;

	[GeneratedRegex(@"\s+")]
	private static partial Regex Whitespace();
}
