namespace SmartSolutionsLab.Yumney.Recipes.Client;

public sealed record RecipeResponse(int? Servings, IReadOnlyList<RecipeIngredientPayload> Ingredients);
