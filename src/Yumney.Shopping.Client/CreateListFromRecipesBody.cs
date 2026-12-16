using SmartSolutionsLab.Yumney.Shared.Quantities;

namespace SmartSolutionsLab.Yumney.Shopping.Client;

/// <summary>Body for create-list-from-recipes POST.</summary>
public sealed record CreateListFromRecipesBody(string Title, IReadOnlyList<CreateListRecipeBody> Recipes);
