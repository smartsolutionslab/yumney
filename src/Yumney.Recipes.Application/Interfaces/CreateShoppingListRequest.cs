namespace SmartSolutionsLab.Yumney.Recipes.Application.Interfaces;

/// <summary>Consumer-flavored shape of a create-shopping-list-from-recipes request.</summary>
/// <param name="Title">List title (e.g. "This week's dinners").</param>
/// <param name="Recipes">Recipes to draw from.</param>
public sealed record CreateShoppingListRequest(string Title, IReadOnlyList<CreateShoppingListRecipe> Recipes);
