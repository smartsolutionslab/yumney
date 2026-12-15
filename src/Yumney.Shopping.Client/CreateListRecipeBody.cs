using SmartSolutionsLab.Yumney.Shared.Quantities;

namespace SmartSolutionsLab.Yumney.Shopping.Client;

/// <summary>One recipe selection inside a create-list-from-recipes body.</summary>
public sealed record CreateListRecipeBody(Guid RecipeIdentifier, int? Servings);
