namespace SmartSolutionsLab.Yumney.Recipes.Application.Interfaces;

/// <summary>Consumer-flavored shape of an add-shopping-item request.</summary>
/// <param name="Name">Ingredient name.</param>
/// <param name="Quantity">Optional quantity; defaults applied upstream when null.</param>
/// <param name="Unit">Optional unit (g, ml, etc.).</param>
public sealed record AddShoppingItemRequest(string Name, decimal? Quantity, string? Unit);
