namespace SmartSolutionsLab.Yumney.Recipes.Client;

public sealed record RecipeIngredientPayload(string Name, decimal? Amount, string? Unit);
