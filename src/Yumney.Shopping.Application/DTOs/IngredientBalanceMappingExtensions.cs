using SmartSolutionsLab.Yumney.Shared.Quantities;
using SmartSolutionsLab.Yumney.Shared.Quantities.Foods;

namespace SmartSolutionsLab.Yumney.Shopping.Application.DTOs;

public static class IngredientBalanceMappingExtensions
{
	public static IngredientBalanceItemDto ToStapleBalanceItem(this IngredientCategory category, string stapleName, FoodNames? names) =>
		new(
			ItemName: stapleName,
			Quantity: null,
			Unit: null,
			Category: category.Value,
			Source: IngredientBalanceSource.Staple,
			Names: names?.ToDto());

	public static IngredientBalanceItemDto Named(this IngredientBalanceItemDto item, FoodNames? names) =>
		item with { Names = names?.ToDto() };

	public static FoodNamesDto ToDto(this FoodNames names) => new(names.German.Value, names.English.Value);

	public static IngredientBalanceDto ToBalanceDto(this IReadOnlyList<IngredientBalanceItemDto> items) =>
		new(items);
}
