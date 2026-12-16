namespace SmartSolutionsLab.Yumney.Recipes.Application.Interfaces;

/// <summary>One recipe selection inside a create-shopping-list request.</summary>
/// <param name="RecipeIdentifier">Recipe identifier resolved from a prior search/get.</param>
/// <param name="Servings">Optional override for servings; null = use recipe default.</param>
public sealed record CreateShoppingListRecipe(Guid RecipeIdentifier, int? Servings);
