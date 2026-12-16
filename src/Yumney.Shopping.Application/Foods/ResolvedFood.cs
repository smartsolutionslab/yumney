using SmartSolutionsLab.Yumney.Shared.Quantities;
using SmartSolutionsLab.Yumney.Shared.Quantities.Foods;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;

namespace SmartSolutionsLab.Yumney.Shopping.Application.Foods;

/// <summary>
/// What a name on a list or recipe turned out to be. <see cref="Names"/> and
/// <see cref="Category"/> are absent when neither the catalogue nor the
/// model knows the item; the key is then derived from the name itself.
/// </summary>
public sealed record ResolvedFood(FoodKey Key, FoodNames? Names, IngredientCategory? Category)
{
	public static ResolvedFood From(CatalogFood food) => new(food.Key, food.Names, food.Category);

	public static ResolvedFood Unknown(ItemName name) => new(FoodKey.From(name.Value), null, null);
}
