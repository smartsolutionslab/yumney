using SmartSolutionsLab.Yumney.Shared.Quantities;
using SmartSolutionsLab.Yumney.Shared.Quantities.Foods;
using SmartSolutionsLab.Yumney.Shopping.Application.Foods;

namespace SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.Foods;

public static class FoodAliasMappingExtensions
{
	public static ResolvedFood ToResolvedFood(this FoodAliasRow row) =>
		new(
			FoodKey.From(row.FoodKey),
			FoodNames.Of(row.GermanName, row.EnglishName),
			row.Category is null ? null : IngredientCategory.From(row.Category));
}
