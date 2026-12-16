using SmartSolutionsLab.Yumney.Shared.Abstractions;
using SmartSolutionsLab.Yumney.Shared.Guards;

namespace SmartSolutionsLab.Yumney.Shared.Quantities.Foods;

/// <summary>Display name of a food in one language, e.g. "Tomaten".</summary>
public sealed record FoodName : IValueObject<string>
{
	public const int MaxLength = 200;

	public string Value { get; }

	private FoodName(string value)
	{
		string validated = Ensure.That(value).IsNotNullOrWhiteSpace().HasMaxLength(MaxLength).AndReturn();
		Value = validated.Trim();
	}

	public static FoodName From(string value) => new(value);

	public static implicit operator string(FoodName obj) => obj.Value;
}
