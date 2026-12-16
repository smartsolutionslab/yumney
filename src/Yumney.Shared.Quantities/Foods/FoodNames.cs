using SmartSolutionsLab.Yumney.Shared.Abstractions;

namespace SmartSolutionsLab.Yumney.Shared.Quantities.Foods;

/// <summary>Display names of one food in every language the UI ships.</summary>
public sealed record FoodNames(FoodName German, FoodName English) : IValueObject
{
	public static FoodNames Of(string german, string english) => new(FoodName.From(german), FoodName.From(english));
}
